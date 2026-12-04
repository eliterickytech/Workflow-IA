using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// ORDEM das secoes finais do prompt (RIC-227, Frente 8).
///
/// O contrato de campos precisa ser a ULTIMA coisa que o agente le. Ate 03/08 ele vinha antes
/// da tarefa, e a tarefa carrega o texto inteiro da issue — mais de dez mil caracteres.
/// ProductOwner, mesa redonda e Arquiteto, tres agentes seguidos, terminaram sem emitir o
/// bloco `step-fields`; sem campo emitido o fluxo nao roteia, e a mesa redonda consumiu uma
/// hora que o proprio Arquiteto depois classificou como dispensavel.
/// </summary>
public class PromptSectionOrderTests
{
  private readonly IRagRetriever _knowledge = Substitute.For<IRagRetriever>();
  private readonly ISkillRepository _skillRepo = Substitute.For<ISkillRepository>();
  private readonly IMCPClient _mcp = Substitute.For<IMCPClient>();
  private readonly IRepositoryContextProvider _repoContext = Substitute.For<IRepositoryContextProvider>();

  private MafAgentComposer NewComposer() => new(
    _knowledge,
    _skillRepo,
    new McpContextCollector(_skillRepo, _mcp, Substitute.For<ILogger<McpContextCollector>>()),
    _repoContext,
    Substitute.For<ILogger<MafAgentComposer>>());

  private static AgentAggregate AgentWithContract()
  {
    var agent = AgentAggregate.Create("ProductOwner", "PO", Guid.NewGuid());
    agent.ReplaceFields(
      new[]
      {
        new AgentFieldSpec(
          "aderencia_refinamento", EAgentFieldType.Text, true, Array.Empty<string>(),
          "Nota de 0 a 100."),
      },
      Guid.NewGuid());
    return agent;
  }

  private async Task<string> ComposeUserTextAsync(AgentAggregate agent)
  {
    var workflow = WorkflowAggregate.Create(
      "sdd-simple", "d", EWorkflowType.Simple, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(agent.Id, agent.Name, 1);

    var composed = await NewComposer().ComposeAsync(
      agent, workflow, workflow.Steps.Single(), "DRHOPERACAO-617 - Padronizar nome",
      "texto longo da issue", "Sprint 8", new List<string>(), null);

    return string.Join("\n\n", composed.Messages.Select(message => message.Text));
  }

  [Fact]
  public async Task Compose_FieldContract_ComesAfterTheTask()
  {
    var userText = await ComposeUserTextAsync(AgentWithContract());

    var taskAt = userText.IndexOf("=== TASK ===", StringComparison.Ordinal);
    var fieldsAt = userText.IndexOf("=== STEP FIELDS ===", StringComparison.Ordinal);

    Assert.True(taskAt >= 0, "A secao de tarefa precisa existir.");
    Assert.True(fieldsAt >= 0, "A secao de contrato de campos precisa existir.");
    Assert.True(
      fieldsAt > taskAt,
      "O contrato de campos tem que ser a ultima coisa lida: antes da tarefa ele fica soterrado "
      + "sob o texto da issue e o agente termina sem emitir os campos (RIC-227, Frente 8).");
  }

  /// <summary>Agente sem contrato nao ganha secao alguma — e a tarefa segue sendo a ultima.</summary>
  [Fact]
  public async Task Compose_WithoutContract_KeepsTaskLast()
  {
    var agent = AgentAggregate.Create("Facilitator", "f", Guid.NewGuid());

    var userText = await ComposeUserTextAsync(agent);

    Assert.DoesNotContain("=== STEP FIELDS ===", userText);
    Assert.Contains("=== TASK ===", userText);
  }
}
