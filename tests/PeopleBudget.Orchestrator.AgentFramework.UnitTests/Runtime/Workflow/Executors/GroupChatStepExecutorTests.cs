using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;

// Cobre o executor de Mesa Redonda (GroupChat): round-robin dos sub-agentes,
// consolidacao pelo facilitador, propagacao de falhas e construcao dos contextos
// de discussao/consolidacao. Backend, composer e resolvers sao mockados.
public class GroupChatStepExecutorTests
{
  [Theory]
  [InlineData("api")]
  [InlineData("cli")]
  public async Task EveryParticipant_PreservesExecutionRouteProviderAndUser(string route)
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var child = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(child.Id);
    _agentRepo.GetByIdAsync(child.Id, Arg.Any<CancellationToken>()).Returns(child);
    BackendReturnsOutputPerAgent();
    var user = UserAggregate.CreateLocal("dev@example.com", "Dev", "hash");
    var provider = AiProviderId.CreateNew();
    var workflow = SampleWorkflow();
    var users = Substitute.For<IUserRepository>();
    users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    var executor = new GroupChatStepExecutor(_agentRepo, _composer, _llmKeyResolver, _backendResolver, users: users);
    await executor.ExecuteAsync(facilitator, workflow, FirstStep(workflow), "act", "ctx", [], null,
      new ResolvedLlmConfig("key", "gpt-5.3-codex", null, "UserToken"), null, user.Id, Guid.NewGuid(), null,
      routeModeOverride: route, llmProviderOverrideId: provider);
    await _llmKeyResolver.Received(1).ResolveAsync(child, user, provider, Arg.Any<CancellationToken>());
    await _backendResolver.Received(2).ExecuteAsync(Arg.Is<AgentExecutionRequest>(request =>
      request.RouteModeOverride == route && request.UserId == user.Id && request.LlmProviderOverrideId == provider), Arg.Any<CancellationToken>());
  }

  private readonly IAgentRepository _agentRepo = Substitute.For<IAgentRepository>();
  private readonly IMafAgentComposer _composer = Substitute.For<IMafAgentComposer>();
  private readonly ILlmKeyResolver _llmKeyResolver = Substitute.For<ILlmKeyResolver>();
  private readonly IAgentExecutionBackendResolver _backendResolver = Substitute.For<IAgentExecutionBackendResolver>();

  public GroupChatStepExecutorTests()
  {
    _llmKeyResolver.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<UserAggregate?>(), Arg.Any<AiProviderId?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedLlmConfig("k", "gpt-4o", null, "tier"));
    _composer.ComposeAsync(
        Arg.Any<AgentAggregate>(), Arg.Any<WorkflowAggregate>(), Arg.Any<WorkflowStepAggregate>(),
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(),
        Arg.Any<string?>(), Arg.Any<ExecutionWorkspaceInfoAggregate?>(), Arg.Any<CancellationToken>(),
        Arg.Any<UserAggregate?>())
      .Returns(new ComposedAgentContext(
        "sys",
        new List<ChatMessage> { new(ChatRole.User, "usr") },
        10,
        Array.Empty<MCPToolResult>()));
  }

  private GroupChatStepExecutor CreateSut()
    => new(_agentRepo, _composer, _llmKeyResolver, _backendResolver);

  private static WorkflowAggregate SampleWorkflow()
  {
    var wf = WorkflowAggregate.Create("wf", "d", EWorkflowType.FullChat, EWorkflowContext.Backend, Guid.NewGuid());
    wf.AddStep(AgentId.CreateNew(), "A", 1);
    return wf;
  }

  private static WorkflowStepAggregate FirstStep(WorkflowAggregate wf) => wf.Steps.First();

  private static AgentAggregate NewAgent(string name, string role)
    => AgentAggregate.Create(name, "d", Guid.NewGuid());

  private void BackendReturnsOutputPerAgent()
  {
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var req = ci.Arg<AgentExecutionRequest>();
        return new AgentExecutionResult("maf", true, $"{req.Agent.Name}-out");
      });
  }

  [Fact]
  public async Task ExecuteAsync_FacilitatorHasNoSubAgents_Throws()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var wf = SampleWorkflow();
    var sut = CreateSut();

    await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null));
  }

  [Fact]
  public async Task ExecuteAsync_SubAgentNotFound_Throws()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns((AgentAggregate?)null);
    var wf = SampleWorkflow();
    var sut = CreateSut();

    await Assert.ThrowsAsync<AgentNotFoundException>(() => sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null));
  }

  [Theory]
  [InlineData("gpt-4o")]
  [InlineData("gpt-4o-mini")]
  [InlineData("gpt-4-turbo")]
  [InlineData("some-other-model")]
  public async Task ExecuteAsync_HappyPath_ConsolidatesAndReturnsResult(string facilitatorModel)
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    BackendReturnsOutputPerAgent();
    var wf = SampleWorkflow();
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string> { "P1" }, null,
      new ResolvedLlmConfig("k", facilitatorModel, null, "t"), null, null, Guid.NewGuid(), null);

    Assert.Equal("Facilitator-out", result.ConsolidatedOutput);
    Assert.Equal(2, result.Turns.Count);
    Assert.Equal("SubOne", result.Turns[0].AgentName);
    Assert.Equal("Facilitator", result.Turns[1].AgentName);
    Assert.True(result.TotalTokensUsed > 0);
    Assert.Equal(0m, result.TotalCostUsd);
    Assert.False(result.AllCostReported);
  }

  [Fact]
  public async Task ExecuteAsync_MultipleSubAgents_AccumulatesTurnsInOrder()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub1 = NewAgent("SubOne", "Reviewer");
    var sub2 = NewAgent("SubTwo", "Architect");
    facilitator.AddSubAgent(sub1.Id);
    facilitator.AddSubAgent(sub2.Id);
    _agentRepo.GetByIdAsync(sub1.Id, Arg.Any<CancellationToken>()).Returns(sub1);
    _agentRepo.GetByIdAsync(sub2.Id, Arg.Any<CancellationToken>()).Returns(sub2);
    BackendReturnsOutputPerAgent();
    var wf = SampleWorkflow();
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null);

    Assert.Equal(new[] { "SubOne", "SubTwo", "Facilitator" }, result.Turns.Select(t => t.AgentName).ToArray());
  }

  [Fact]
  public async Task ExecuteAsync_PreviousOutputProvided_IncludesPreviousBlockInContext()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    var contexts = new List<string>();
    _backendResolver.ExecuteAsync(Arg.Do<AgentExecutionRequest>(r => contexts.Add(r.ActivityContext)), Arg.Any<CancellationToken>())
      .Returns(ci => new AgentExecutionResult("maf", true, $"{ci.Arg<AgentExecutionRequest>().Agent.Name}-out"));
    var wf = SampleWorkflow();
    var sut = CreateSut();

    await sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "base-ctx", new List<string>(), "PRIOR-DATA",
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null);

    Assert.Contains(contexts, c => c.Contains("=== PREVIOUS STEP OUTPUT ===") && c.Contains("PRIOR-DATA"));
  }

  [Fact]
  public async Task ExecuteAsync_NoPreviousOutput_OmitsPreviousBlock()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    var subContext = string.Empty;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var req = ci.Arg<AgentExecutionRequest>();
        if (req.Agent.Name == "SubOne") subContext = req.ActivityContext;
        return new AgentExecutionResult("maf", true, $"{req.Agent.Name}-out");
      });
    var wf = SampleWorkflow();
    var sut = CreateSut();

    await sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "base-ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null);

    Assert.DoesNotContain("=== PREVIOUS STEP OUTPUT ===", subContext);
  }

  [Fact]
  public async Task ExecuteAsync_SubAgentBackendFails_Throws()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", false, "", "subfail"));
    var wf = SampleWorkflow();
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null));
    Assert.Contains("subfail", ex.Message);
  }

  [Fact]
  public async Task ExecuteAsync_FacilitatorConsolidationFails_Throws()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(ci =>
      {
        var req = ci.Arg<AgentExecutionRequest>();
        return req.Agent.Name == "Facilitator"
          ? new AgentExecutionResult("maf", false, "", "consolidation-error")
          : new AgentExecutionResult("maf", true, $"{req.Agent.Name}-out");
      });
    var wf = SampleWorkflow();
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null));
    Assert.Contains("consolidation-error", ex.Message);
  }

  [Fact]
  public async Task ExecuteAsync_CancelledToken_Throws()
  {
    var facilitator = NewAgent("Facilitator", "Facilitator");
    var sub = NewAgent("SubOne", "Reviewer");
    facilitator.AddSubAgent(sub.Id);
    _agentRepo.GetByIdAsync(sub.Id, Arg.Any<CancellationToken>()).Returns(sub);
    BackendReturnsOutputPerAgent();
    var wf = SampleWorkflow();
    var sut = CreateSut();
    using var cts = new CancellationTokenSource();
    cts.Cancel();

    await Assert.ThrowsAsync<OperationCanceledException>(() => sut.ExecuteAsync(
      facilitator, wf, FirstStep(wf), "act", "ctx", new List<string>(), null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "t"), null, null, Guid.NewGuid(), null, cts.Token));
  }
}
