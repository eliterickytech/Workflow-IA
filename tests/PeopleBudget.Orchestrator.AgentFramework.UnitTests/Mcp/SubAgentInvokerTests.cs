using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using User = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Mcp;

public class SubAgentInvokerTests
{
  [Theory]
  [InlineData("api")]
  [InlineData("cli")]
  public async Task Delegation_PreservesOwnerRouteAndExplicitProvider(string route)
  {
    var user = User.CreateLocal("dev@example.com", "Dev", "hash");
    var provider = AiProviderId.CreateNew();
    var child = ExecutionTestFactory.CreateAgent("DevopsEngineer");
    var parent = ExecutionTestFactory.CreateRequest() with
    {
      UserId = user.Id, RouteModeOverride = route, LlmProviderOverrideId = provider
    };
    var users = Substitute.For<IUserRepository>();
    users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    var composer = Substitute.For<IMafAgentComposer>();
    composer.ComposeAsync(child, parent.Workflow, parent.Step, parent.Activity, "", "", [],
      null, parent.Workspace, default, executionProjectId: parent.ProjectId)
      .ReturnsForAnyArgs(new ComposedAgentContext("instructions", [], 0, []));
    var resolver = Substitute.For<ILlmKeyResolver>();
    var llm = new ResolvedLlmConfig("user-key", "gpt-5.3-codex", null, "UserToken", "codex");
    resolver.ResolveAsync(child, user, provider, Arg.Any<CancellationToken>()).Returns(llm);
    var backend = Substitute.For<IAgentExecutionBackendResolver>();
    backend.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(new AgentExecutionResult("maf", true, "done"));
    var services = Substitute.For<IServiceProvider>();
    services.GetService(typeof(IUserRepository)).Returns(users);
    services.GetService(typeof(IMafAgentComposer)).Returns(composer);
    services.GetService(typeof(ILlmKeyResolver)).Returns(resolver);
    services.GetService(typeof(IAgentExecutionBackendResolver)).Returns(backend);

    Assert.Equal("done", await new SubAgentInvoker(services, NullLogger<SubAgentInvoker>.Instance).InvokeAsync(parent, child, "Execute a tarefa"));

    await backend.Received(1).ExecuteAsync(Arg.Is<AgentExecutionRequest>(request => request.UserId == user.Id
      && request.RouteModeOverride == route && request.LlmProviderOverrideId == provider && request.LlmConfig == llm
      && request.SubAgentDepth == 1), Arg.Any<CancellationToken>());
  }
}
