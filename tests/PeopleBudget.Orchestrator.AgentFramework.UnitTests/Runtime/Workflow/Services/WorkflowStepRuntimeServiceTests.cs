using PeopleBudget.Orchestrator.Application.Models.Cli;
using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Services;

// Cobre o servico de runtime de step: roteamento GroupChat vs tool-loop, tratamento
// de falha do backend, parsing e limites das chamadas de ferramenta MCP e o loop
// de iteracoes. Backend, composer, catalogo e cliente MCP sao mockados.
public partial class WorkflowStepRuntimeServiceTests
{
  private readonly IMafAgentComposer _composer = Substitute.For<IMafAgentComposer>();
  private readonly IAgentExecutionBackendResolver _backendResolver = Substitute.For<IAgentExecutionBackendResolver>();
  private readonly IAgentMcpToolCatalog _mcpToolCatalog = Substitute.For<IAgentMcpToolCatalog>();
  private readonly IMCPClient _mcpClient = Substitute.For<IMCPClient>();
  private readonly IGroupChatStepExecutor _groupChatExecutor = Substitute.For<IGroupChatStepExecutor>();

  public WorkflowStepRuntimeServiceTests()
  {
    _mcpToolCatalog.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedAgentMcpToolCatalog(
        Array.Empty<ResolvedAgentMcpTool>(), new List<string> { "db_find" }, new List<string> { "srv" }));
    StubComposer("sys", "usr", 10);
  }

  private void StubComposer(string instructions, string userText, int estimatedTokens)
    => _composer.ComposeAsync(
        Arg.Any<AgentAggregate>(), Arg.Any<WorkflowAggregate>(), Arg.Any<WorkflowStepAggregate>(),
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(),
        Arg.Any<string?>(), Arg.Any<ExecutionWorkspaceInfoAggregate?>(), Arg.Any<CancellationToken>(),
        Arg.Any<UserAggregate?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<decimal?>(),
        Arg.Any<string?>(), Arg.Any<bool>(),
        Arg.Any<PeopleBudget.Orchestrator.Application.Models.Execution.ActivityArtifacts?>(), Arg.Any<Guid?>())
      .Returns(new ComposedAgentContext(
        instructions,
        new List<ChatMessage> { new(ChatRole.User, userText) },
        estimatedTokens,
        Array.Empty<MCPToolResult>()));

  private WorkflowStepRuntimeService CreateSut()
    => new(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor);

  // O modelo do agente precisa passar na validacao de ModelName (prefixo conhecido);
  // o modelo usado para custo vem de LlmConfig.ModelName, que aceita qualquer string.
  private static WorkflowStepExecutionContext Context(WorkflowStepAggregate step, string costModel = "gpt-4o")
  {
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "sprint", "act", "ctx", new List<string> { "P1" });
    var agent = AgentAggregate.Create("Dev", "d", Guid.NewGuid());
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.FullGraph);
    return new WorkflowStepExecutionContext(
      execution, agent, workflow, step, "act", "ctx", new List<string> { "P1" }, null,
      new ResolvedLlmConfig("k", costModel, null, "tier"), null);
  }

  private static WorkflowStepAggregate NormalStep()
    => WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), stepType: EStepType.Normal);

  private static WorkflowStepAggregate GroupChatStep()
    => WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), stepType: EStepType.GroupChat);

  private static string ToolBlock(string innerJson) => "```mcp-tool\n" + innerJson + "\n```";

  [Fact]
  public async Task StepRepositoryIsSharedByPromptAndBackendIncludingOwnerOnResume()
  {
    var context = Context(NormalStep());
    var owner = Guid.NewGuid();
    var execution = WorkflowExecutionAggregate.Start(WorkflowId.CreateNew(), "S", "DRHOPERACAO-919", "ctx", ["Worker-Products"], ownerUserId: owner.ToString());
    var original = new ExecutionWorkspaceInfoAggregate("root", "management", "management", "DRHOPERACAO-919", "artifacts", "logs");
    var resolved = original with { SourceRepositoryPath = "worker-product", RepositoryPath = "worker-product" };
    execution.SetWorkspace(original);
    context = context with { Execution = execution, Projects = ["Worker-Products"] };
    var resolver = Substitute.For<IStepWorkspaceResolver>();
    resolver.ResolveForStepAsync(original, Arg.Any<string?>(), owner, Arg.Any<CancellationToken>(),
      Arg.Any<IReadOnlyCollection<string>?>(), Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<bool>()).Returns(resolved);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ok"));
    var sut = new WorkflowStepRuntimeService(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor, stepWorkspace: resolver);

    await sut.ExecuteAsync(context, CancellationToken.None);

    await _backendResolver.Received(1).ExecuteAsync(Arg.Is<AgentExecutionRequest>(request => request.Workspace == resolved && request.UserId!.Value == owner), Arg.Any<CancellationToken>());
    await _composer.Received(1).ComposeAsync(Arg.Any<AgentAggregate>(), Arg.Any<WorkflowAggregate>(), Arg.Any<WorkflowStepAggregate>(),
      Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(), Arg.Any<string?>(), resolved,
      Arg.Any<CancellationToken>(), Arg.Any<UserAggregate?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<decimal?>(),
      Arg.Any<string?>(), Arg.Any<bool>(), Arg.Any<ActivityArtifacts?>(), Arg.Any<Guid?>());
    Assert.Equal(original, execution.Workspace);
  }

  // ── GroupChat routing ─────────────────────────────────────────────────────

  [Fact]
  public async Task ExecuteAsync_GroupChatStep_DelegatesAndRecordsTurns()
  {
    var context = Context(GroupChatStep());
    var turns = new List<GroupChatTurn>
    {
      new("SubOne", "sub-output", 5, 0.01m),
      new("Facilitator", "final-output", 7, 0.02m)
    };
    _groupChatExecutor.ExecuteAsync(
        Arg.Any<AgentAggregate>(), Arg.Any<WorkflowAggregate>(), Arg.Any<WorkflowStepAggregate>(),
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(), Arg.Any<string?>(),
        Arg.Any<ResolvedLlmConfig>(), Arg.Any<ExecutionWorkspaceInfoAggregate?>(),
        Arg.Any<UserId?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>(),
        Arg.Any<Func<GroupChatTurnProgress, CancellationToken, Task>?>(),
        Arg.Any<Func<GroupChatTurnProgress, CancellationToken, Task>?>())
      .Returns(new GroupChatResult("final-output", 42, 1.5m, turns));
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(context, CancellationToken.None);

    Assert.Equal("final-output", result.Output);
    Assert.Equal(42, result.TokensUsed);
    Assert.Equal(1.5m, result.CostUsd);
    Assert.Equal(2, context.Execution.Actions.Count(a => a.ActionType == "groupchat.turn"));
    await _backendResolver.DidNotReceive().ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  private WorkflowStepRuntimeService CreateSutWithBudget(decimal maxCostUsd, int maxTokens)
    => new(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor,
      budget: Microsoft.Extensions.Options.Options.Create(
        new PeopleBudget.Orchestrator.Application.Configuration.ExecutionBudgetOptions
        {
          MaxExecutionCostUsd = maxCostUsd,
          MaxExecutionTokens = maxTokens
        }));

  private static WorkflowStepExecutionContext SpentContext(
    WorkflowStepAggregate step, int tokens, decimal cost)
  {
    var context = Context(step);
    context.Execution.AddStepResult(AgentId.CreateNew(), "Anterior", 0, tokens, cost, "ok");
    return context;
  }

  /// <summary>RIC-271: teto em token, conferido antes de invocar o agente.</summary>
  [Fact]
  public async Task ExecuteAsync_TokenCeilingReached_StopsBeforeInvokingTheAgent()
  {
    var context = SpentContext(NormalStep(), tokens: 1_500, cost: 0m);
    var sut = CreateSutWithBudget(maxCostUsd: 0m, maxTokens: 1_000);

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => sut.ExecuteAsync(context, CancellationToken.None));

    Assert.Contains("teto de tokens", ex.Message);
    Assert.Contains("MaxExecutionTokens", ex.Message);
    await _backendResolver.DidNotReceive().ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-271: a guarda so rodava no tool-loop, e a mesa redonda, o step mais caro,
  /// comecava com o teto estourado.</summary>
  [Fact]
  public async Task ExecuteAsync_GroupChatStepOverCostCeiling_StopsBeforeTheRoundTable()
  {
    var context = SpentContext(GroupChatStep(), tokens: 10, cost: 30m);
    var sut = CreateSutWithBudget(maxCostUsd: 25m, maxTokens: 0);

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => sut.ExecuteAsync(context, CancellationToken.None));

    Assert.Contains("teto de gasto", ex.Message);
    await _groupChatExecutor.DidNotReceiveWithAnyArgs().ExecuteAsync(
      default!, default!, default!, default!, default!, default!, default, default!, default,
      default, default, default, default, default, default);
  }

  [Fact]
  public async Task ExecuteAsync_WithinBothCeilings_RunsNormally()
  {
    var context = SpentContext(NormalStep(), tokens: 500, cost: 5m);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ok"));
    var sut = CreateSutWithBudget(maxCostUsd: 25m, maxTokens: 1_000);

    var result = await sut.ExecuteAsync(context, CancellationToken.None);

    Assert.Equal("ok", result.Output);
  }

  // ── Tool loop ─────────────────────────────────────────────────────────────

  [Fact]
  public async Task ExecuteAsync_NormalStepNoToolCalls_ReturnsBackendOutput()
  {
    var context = Context(NormalStep());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "plain final answer"));
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(context, CancellationToken.None);

    Assert.Equal("plain final answer", result.Output);
    Assert.Contains(context.Execution.Actions, a => a.ActionType == "backend.maf" && a.Status == "Success");
    await _mcpClient.DidNotReceive().InvokeToolAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
  }

  /// <summary>
  /// Sem custo informado pela CLI, o custo e desconhecido: zero e marcado como nao reportado.
  /// Antes vinha de uma tabela de precos de gpt-4o que nao tinha nenhum dos providers reais.
  /// </summary>
  [Theory]
  [InlineData("claude-sonnet-5")]
  [InlineData("gpt-4o")]
  public async Task ExecuteAsync_SemCustoInformado_GravaZeroENaoReportado(string model)
  {
    var context = Context(NormalStep(), model);
    StubComposer(string.Empty, string.Empty, 0);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ABCDEFGH"));
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(context, CancellationToken.None);

    Assert.Equal(2, result.TokensUsed);
    Assert.Equal(0m, result.CostUsd);
    Assert.False(result.CostReported);
  }

  [Fact]
  public async Task ExecuteAsync_CustoInformadoPelaCli_EUsadoEMarcadoComoReportado()
  {
    var context = Context(NormalStep());
    StubComposer(string.Empty, string.Empty, 0);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ok", Usage: new CliUsage(10, 5, 100, 0, 0.42m)));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.Equal(0.42m, result.CostUsd);
    Assert.True(result.CostReported);
  }

  [Fact]
  public async Task ExecuteAsync_CustoZeroInformado_ContaComoNaoReportado()
  {
    var context = Context(NormalStep());
    StubComposer(string.Empty, string.Empty, 0);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ok", Usage: new CliUsage(10, 5, 0, 0, 0m)));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.Equal(15, result.TokensUsed);
    Assert.False(result.CostReported);
  }

  [Fact]
  public async Task ExecuteAsync_SemUsageDaRota_MarcaEstimado()
  {
    var context = Context(NormalStep());
    StubComposer(string.Empty, string.Empty, 0);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ABCDEFGH"));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.True(result.Usage!.Estimated);
    Assert.Equal(PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.StepRunUsageDetail.EstimateSource, result.Usage.Source);
  }

  [Fact]
  public async Task ExecuteAsync_UsageRealDaApi_NaoEstimadoComQuebraEFonte()
  {
    var context = Context(NormalStep());
    StubComposer(string.Empty, string.Empty, 0);
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "ok", Usage: new CliUsage(10, 5, 100, 0, 0m), UsageSource: "api:openai"));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.Equal(115, result.TokensUsed);
    Assert.False(result.Usage!.Estimated);
    Assert.Equal("api:openai", result.Usage.Source);
    Assert.Equal((10L, 5L, 100L), (result.Usage.InputTokens!.Value, result.Usage.OutputTokens!.Value, result.Usage.CacheReadTokens!.Value));
  }

  [Fact]
  public async Task ExecuteAsync_BackendFails_Throws()
  {
    var context = Context(NormalStep());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", false, "", "backend boom"));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(context, CancellationToken.None));
    Assert.Contains("backend boom", ex.Message);
    Assert.Contains(context.Execution.Actions, a => a.ActionType == "backend.maf" && a.Status == "Failed");
  }

  [Fact]
  public async Task ExecuteAsync_TooManyToolCalls_Throws()
  {
    var context = Context(NormalStep());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true,
        ToolBlock("[{\"tool\":\"a\"},{\"tool\":\"b\"},{\"tool\":\"c\"},{\"tool\":\"d\"}]")));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(context, CancellationToken.None));
    Assert.Contains("above limit", ex.Message);
  }

  [Fact]
  public async Task ExecuteAsync_ToolCallFails_ThrowsAndRecordsMcpAction()
  {
    var context = Context(NormalStep());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, ToolBlock("{ \"tool\": \"db_find\", \"arguments\": {} }")));
    _mcpClient.InvokeToolAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(false, "", "tool boom", "srv", "db_find", "read", DateTime.UtcNow, DateTime.UtcNow));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(context, CancellationToken.None));
    Assert.Contains("tool boom", ex.Message);
    Assert.Contains(context.Execution.Actions, a => a.ActionType == "mcp.read" && a.Status == "Failed");
  }

  [Fact]
  public async Task ExecuteAsync_ToolCallThenFinalOutput_ReturnsFinalOutput()
  {
    var context = Context(NormalStep());
    var backendCalls = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(_ =>
      {
        backendCalls++;
        return backendCalls == 1
          ? new AgentExecutionResult("maf", true, ToolBlock("{ \"tool\": \"db_find\", \"arguments\": { \"c\": \"agents\" } }"))
          : new AgentExecutionResult("maf", true, "resolved final answer");
      });
    _mcpClient.InvokeToolAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, "tool result data", null, "srv", "db_find", "read", DateTime.UtcNow, DateTime.UtcNow));
    var sut = CreateSut();

    var result = await sut.ExecuteAsync(context, CancellationToken.None);

    Assert.Equal("resolved final answer", result.Output);
    Assert.Contains(context.Execution.Actions, a => a.ActionType == "mcp.read" && a.Status == "Success");
    await _mcpClient.Received(1).InvokeToolAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>());
  }

  [Fact]
  public async Task ExecuteAsync_ExceedsIterationLimit_Throws()
  {
    var context = Context(NormalStep());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, ToolBlock("{ \"tool\": \"db_find\", \"arguments\": {} }")));
    _mcpClient.InvokeToolAsync(Arg.Any<string>(), Arg.Any<Dictionary<string, object>>(), Arg.Any<CancellationToken>(), Arg.Any<MCPInvocationContext?>())
      .Returns(new MCPToolResult(true, "tool result", null, "srv", "db_find", "read", DateTime.UtcNow, DateTime.UtcNow));
    var sut = CreateSut();

    var ex = await Assert.ThrowsAsync<DomainException>(() => sut.ExecuteAsync(context, CancellationToken.None));
    Assert.Contains("iteration limit", ex.Message);
  }
}
