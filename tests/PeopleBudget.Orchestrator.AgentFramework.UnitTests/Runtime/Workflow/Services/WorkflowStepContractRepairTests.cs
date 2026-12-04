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
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using WorkflowExecutionAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Workflow.Services;

/// <summary>
/// Cobre o turno de reparo do contrato de campos (RIC-116). O agente de CLI devolve
/// relatorio para humano e o bloco <c>step-fields</c> se perde; em vez de reexecutar o
/// step inteiro, o runtime pede o bloco sozinho numa segunda chamada e so entao desiste.
/// </summary>
public class WorkflowStepContractRepairTests
{
  private readonly IMafAgentComposer _composer = Substitute.For<IMafAgentComposer>();
  private readonly IAgentExecutionBackendResolver _backendResolver = Substitute.For<IAgentExecutionBackendResolver>();
  private readonly IAgentMcpToolCatalog _mcpToolCatalog = Substitute.For<IAgentMcpToolCatalog>();
  private readonly IMCPClient _mcpClient = Substitute.For<IMCPClient>();
  private readonly IGroupChatStepExecutor _groupChatExecutor = Substitute.For<IGroupChatStepExecutor>();
  private readonly PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IPromptTemplateRepository _templates = Substitute.For<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IPromptTemplateRepository>();

  public WorkflowStepContractRepairTests()
  {
    _templates.GetByNameAsync(PeopleBudget.Orchestrator.Domain.Catalogs.AgentPromptTemplateNames.CliContractRepair, Arg.Any<CancellationToken>())
      .Returns(PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate.PromptTemplate.Create("repair", "Corrija somente formato: {{ContractViolations}}", Guid.NewGuid()));
    _mcpToolCatalog.ResolveAsync(Arg.Any<AgentAggregate>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedAgentMcpToolCatalog(
        Array.Empty<ResolvedAgentMcpTool>(), new List<string>(), new List<string>()));

    _composer.ComposeAsync(
        Arg.Any<AgentAggregate>(), Arg.Any<WorkflowAggregate>(), Arg.Any<WorkflowStepAggregate>(),
        Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<List<string>>(),
        Arg.Any<string?>(), Arg.Any<ExecutionWorkspaceInfoAggregate?>(), Arg.Any<CancellationToken>(),
        Arg.Any<UserAggregate?>())
      .Returns(new ComposedAgentContext(
        "sys",
        new List<ChatMessage> { new(ChatRole.User, "tarefa") },
        10,
        Array.Empty<MCPToolResult>()));
  }

  private WorkflowStepRuntimeService CreateSut()
    => new(_composer, _backendResolver, _mcpToolCatalog, _mcpClient, _groupChatExecutor, promptTemplates: _templates);

  /// <summary>Agente com o contrato minimo do ProductOwnerFinal: um campo obrigatorio
  /// cujo valor e o que o fluxo le para fechar a execucao.</summary>
  private static AgentAggregate AgentWithContract()
  {
    var agent = AgentAggregate.Create("Dev", "d", Guid.NewGuid());
    agent.ReplaceFields(
      new[]
      {
        new AgentFieldSpec(
          "parecer",
          EAgentFieldType.Text,
          Required: true,
          AllowedValues: new List<string> { "entregue", "ajustar" },
          Description: "Desfecho da atividade.")
      },
      Guid.NewGuid());
    return agent;
  }

  private static WorkflowStepExecutionContext Context(AgentAggregate agent)
  {
    var execution = WorkflowExecutionAggregate.Start(
      WorkflowId.CreateNew(), "sprint", "act", "ctx", new List<string> { "P1" });
    var step = WorkflowStepReflectionFactory.CreateStep(1, AgentId.CreateNew(), stepType: EStepType.Normal);
    var workflow = WorkflowStepReflectionFactory.WorkflowWith(EWorkflowType.FullGraph);
    return new WorkflowStepExecutionContext(
      execution, agent, workflow, step, "act", "ctx", new List<string> { "P1" }, null,
      new ResolvedLlmConfig("k", "gpt-4o", null, "tier"), null);
  }

  private static string FieldsBlock(string parecer)
    => "```step-fields\n{ \"parecer\": \"" + parecer + "\" }\n```";

  [Fact]
  public async Task ReparoNaoPromoveParecerNegativoEIncluiOsTokensDaSegundaChamada()
  {
    var agent = AgentWithContract();
    agent.ReplaceFields(agent.Fields.Append(new AgentFieldSpec("extra", EAgentFieldType.Text, true, [], "campo obrigatorio")), Guid.NewGuid());
    var context = Context(agent);
    var call = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(_ => ++call == 1
      ? new AgentExecutionResult("maf", true, FieldsBlock("ajustar"), Usage: new PeopleBudget.Orchestrator.Application.Models.Cli.CliUsage(10, 5, 20, 0, 0m), UsageSource: "cli:codex")
      : new AgentExecutionResult("maf", true, "```step-fields\n{\"parecer\":\"entregue\",\"extra\":\"ok\"}\n```", Usage: new PeopleBudget.Orchestrator.Application.Models.Cli.CliUsage(2, 3, 4, 0, 0m), UsageSource: "cli:codex"));
    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);
    Assert.True(result.Fields!.HasViolations);
    Assert.Equal("ajustar", result.Fields.Fields["parecer"].Single());
    Assert.Equal(44, result.TokensUsed);
    Assert.Equal(12, result.Usage!.InputTokens);
    Assert.Equal(24, result.Usage.CacheReadTokens);
    Assert.False(result.CostReported);
    Assert.True(result.RepositoryEditedDirectly);
  }

  /// <summary>Relatorio do agente de CLI como veio na execucao f46660cd: os campos
  /// aparecem em prosa, fora de qualquer bloco cercado.</summary>
  private const string ProseReport =
    "# Step 5 — APROVADO, certeza 82/100\n\n**parecer:** entregue — nenhuma pendencia bloqueante.";

  [Fact]
  public async Task SemViolacao_NaoPedeReparo()
  {
    var context = Context(AgentWithContract());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "relatorio\n" + FieldsBlock("entregue")));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.False(result.Fields!.HasViolations);
    await _backendResolver.Received(1).ExecuteAsync(
      Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task BlockedAttemptWithEmptyFilesMakesOnlyOneModelCall()
  {
    var agent = AgentWithContract();
    agent.ReplaceFields(Parsing.BlockedDeliveryContractTests.Contract, Guid.NewGuid());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(
      new AgentExecutionResult("maf", true, "```step-fields\n{\"arquivos_tocados\":[],\"entrega_status\":\"bloqueado\",\"entrega_pendencia\":\"Escopo pendente\",\"repository_path\":\"repo\"}\n```"));
    var result = await CreateSut().ExecuteAsync(Context(agent), CancellationToken.None);
    Assert.False(result.Fields!.HasViolations);
    Assert.Equal("bloqueado", result.Fields.Fields["entrega_status"].Single());
    await _backendResolver.Received(1).ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RepairMayReturnOnlyTheMissingFieldWithoutRepeatingValidDecision()
  {
    var agent = AgentWithContract();
    agent.ReplaceFields(agent.Fields.Append(new AgentFieldSpec("extra", EAgentFieldType.Text, true, [], "Obrigatorio")), Guid.NewGuid());
    var calls = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>()).Returns(_ => ++calls == 1
      ? new AgentExecutionResult("maf", true, FieldsBlock("ajustar"))
      : new AgentExecutionResult("maf", true, "```step-fields\n{\"extra\":\"ok\"}\n```"));
    var result = await CreateSut().ExecuteAsync(Context(agent), CancellationToken.None);
    Assert.False(result.Fields!.HasViolations);
    Assert.Equal("ajustar", result.Fields.Fields["parecer"].Single());
  }

  [Fact]
  public async Task CamposEmProsa_PedeReparoEAproveitaOBloco()
  {
    var context = Context(AgentWithContract());
    var chamada = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(_ => ++chamada == 1
        ? new AgentExecutionResult("maf", true, ProseReport)
        : new AgentExecutionResult("maf", true, FieldsBlock("entregue")));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.False(result.Fields!.HasViolations);
    Assert.Equal("entregue", result.Fields.Fields["parecer"].Single());
    await _backendResolver.Received(2).ExecuteAsync(
      Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  /// <summary>O texto do step continua sendo o RELATORIO original: o turno de reparo
  /// produz campos, nao entrega. Trocar a saida apagaria o trabalho descrito.</summary>
  [Fact]
  public async Task Reparo_PreservaASaidaOriginalDoStep()
  {
    var context = Context(AgentWithContract());
    var chamada = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(_ => ++chamada == 1
        ? new AgentExecutionResult("maf", true, ProseReport)
        : new AgentExecutionResult("maf", true, FieldsBlock("entregue")));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.Equal(ProseReport, result.Output);
    Assert.DoesNotContain("step-fields", result.Output);
  }

  [Fact]
  public async Task ReparoTambemSemBloco_MantemAViolacaoENaoInsiste()
  {
    var context = Context(AgentWithContract());
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, ProseReport));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.True(result.Fields!.HasViolations);
    await _backendResolver.Received(2).ExecuteAsync(
      Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  /// <summary>Reparo que explode nao pode derrubar um step cujo trabalho ja foi feito:
  /// o resultado volta com a violacao original e a execucao segue.</summary>
  [Fact]
  public async Task ReparoQueFalha_NaoDerrubaOStep()
  {
    var context = Context(AgentWithContract());
    var chamada = 0;
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns<AgentExecutionResult>(_ => ++chamada == 1
        ? new AgentExecutionResult("maf", true, ProseReport)
        : throw new InvalidOperationException("sessao expirada"));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.True(result.Fields!.HasViolations);
    Assert.Equal(ProseReport, result.Output);
  }

  [Fact]
  public async Task AgenteSemContrato_NaoPedeReparo()
  {
    var context = Context(AgentAggregate.Create("Dev", "d", Guid.NewGuid()));
    _backendResolver.ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new AgentExecutionResult("maf", true, "relatorio sem bloco nenhum"));

    var result = await CreateSut().ExecuteAsync(context, CancellationToken.None);

    Assert.False(result.Fields!.HasViolations);
    await _backendResolver.Received(1).ExecuteAsync(
      Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }
}
