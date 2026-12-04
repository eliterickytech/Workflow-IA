using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>RIC-213: os blocos identicos entre agentes (guardrails globais e de
/// projeto) saem do documento do agente e passam a ser injetados de uma copia
/// unica. Cobre ordem, escopo por projeto e o que acontece quando a carga
/// falha.</summary>
public class SharedInstructionInjectionTests
{
  [Fact]
  public void SharedAgentReceivesOnlyTheExecutionProjectOverlay()
  {
    var project = Guid.NewGuid();
    var section = PromptSections.BuildAgentInstructionsSection(NewAgent(), null, new[]
    {
      SharedInstruction.Create("global-guardrails", "GLOBAL", 0),
      SharedInstruction.Create("project-guardrails", "ATIVO", 1, project),
      SharedInstruction.Create("project-guardrails", "OUTRO", 1, Guid.NewGuid())
    }, project);

    Assert.Contains("GLOBAL", section);
    Assert.Contains("ATIVO", section);
    Assert.DoesNotContain("OUTRO", section);
  }

  private static AgentAggregate NewAgent(Guid? projectId = null)
  {
    var agent = AgentAggregate.Create("Piloto", "descricao", Guid.NewGuid());
    if (projectId is not null)
      agent.AssignProject(projectId, Guid.NewGuid());
    return agent;
  }

  [Fact]
  public void SharedBlockIsInjectedWithItsCategoryLabel()
  {
    var agent = NewAgent();
    agent.AddInstruction("guardrails", "Regra propria do papel.", 2);

    var section = PromptSections.BuildAgentInstructionsSection(
      agent, null, new[] { SharedInstruction.Create("global-guardrails", "Regra global.", 1) });

    Assert.Contains("[global-guardrails] Regra global.", section);
    Assert.Contains("[guardrails] Regra propria do papel.", section);
  }

  /// <summary>A extracao preservou o `order` original de cada bloco: o texto
  /// montado tem que sair na mesma sequencia de antes.</summary>
  [Fact]
  public void SharedBlockRespectsTheOriginalOrderAmongTheAgentBlocks()
  {
    var agent = NewAgent();
    agent.AddInstruction("guardrails", "SEGUNDO", 20);

    var section = PromptSections.BuildAgentInstructionsSection(
      agent, null, new[] { SharedInstruction.Create("global-guardrails", "PRIMEIRO", 10) });

    Assert.True(
      section.IndexOf("PRIMEIRO", StringComparison.Ordinal)
      < section.IndexOf("SEGUNDO", StringComparison.Ordinal));
  }

  [Fact]
  public void BlockOfAnotherProjectIsNotInjected()
  {
    var mine = Guid.NewGuid();
    var other = Guid.NewGuid();
    var agent = NewAgent(mine);
    agent.AddInstruction("guardrails", "Regra propria.", 2);

    var section = PromptSections.BuildAgentInstructionsSection(agent, null, new[]
    {
      SharedInstruction.Create("project-guardrails", "DO MEU PROJETO", 1, mine),
      SharedInstruction.Create("project-guardrails", "DE OUTRO PROJETO", 1, other),
    });

    Assert.Contains("DO MEU PROJETO", section);
    Assert.DoesNotContain("DE OUTRO PROJETO", section);
  }

  [Fact]
  public void BlockWithoutProjectAppliesToEveryAgent()
  {
    var agent = NewAgent(Guid.NewGuid());
    agent.AddInstruction("guardrails", "Regra propria.", 2);

    var section = PromptSections.BuildAgentInstructionsSection(
      agent, null, new[] { SharedInstruction.Create("global-guardrails", "VALE PARA TODOS", 1) });

    Assert.Contains("VALE PARA TODOS", section);
  }

  [Fact]
  public void InactiveBlockIsNotInjected()
  {
    var agent = NewAgent();
    agent.AddInstruction("guardrails", "Regra propria.", 2);
    var inactive = SharedInstruction.Create("global-guardrails", "DESATIVADO", 1);
    typeof(SharedInstruction).GetProperty(nameof(SharedInstruction.IsActive))!
      .SetValue(inactive, false);

    var section = PromptSections.BuildAgentInstructionsSection(agent, null, new[] { inactive });

    Assert.DoesNotContain("DESATIVADO", section);
  }

  /// <summary>Sem blocos compartilhados o agente ainda monta o prompt com o que
  /// e dele — a carga dos compartilhados falhar nao pode zerar a secao.</summary>
  [Fact]
  public void AgentBlocksSurviveWhenSharedInstructionsAreUnavailable()
  {
    var agent = NewAgent();
    agent.AddInstruction("guardrails", "Regra propria.", 2);

    var section = PromptSections.BuildAgentInstructionsSection(agent, null, null);

    Assert.Contains("Regra propria.", section);
  }
}
