using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// O guardrail de ESCOPO DE ESCRITA chega ao prompt de todo agente (RIC-235).
///
/// <para>Em 10/08/2026 um Product Owner gravou artefatos e REMOVEU arquivos no
/// `hr-peoplebudget-instructions` — repositorio que nao era o da execucao nem um dos
/// subprojetos declarados. Nenhum guardrail o barrou: nenhum falava de ONDE escrever.</para>
/// </summary>
public class WriteScopeGuardrailTests
{
  private const string Category = "escopo-de-escrita";

  private static Agent AgentWithForm()
  {
    var agent = Agent.Create("ProductOwner", "Product Owner.", Guid.NewGuid());
    agent.AddInstruction("instructions", "# Papel", 1);
    return agent;
  }

  private static SharedInstruction Guardrail(Guid? projectId = null)
    => SharedInstruction.Create(
      Category,
      "Artefatos vao exclusivamente em data/{slug}/out/{ISSUE}/. NAO grave em repositorio que "
      + "nao veio no seu prompt. NAO remova nem mova arquivo fora do seu RepositoryPath.",
      order: 10,
      projectId: projectId);

  [Fact]
  public void Guardrail_ShouldEntrarNoBlocoDeInstrucoes()
  {
    var section = PromptSections.BuildAgentInstructionsSection(
      AgentWithForm(), form: null, shared: [Guardrail()]);

    Assert.Contains($"[{Category}]", section);
    Assert.Contains("data/{slug}/out/{ISSUE}/", section);
    Assert.Contains("NAO grave em repositorio que nao veio no seu prompt", section);
  }

  /// <summary>Sem `projectId`, o bloco e GLOBAL: vale para qualquer execucao. Amarra-lo a um
  /// projeto deixaria os demais sem a regra — e o incidente nao foi especifico de projeto.</summary>
  [Fact]
  public void Guardrail_SemProjeto_ShouldValerParaQualquerExecucao()
  {
    var guardrail = Guardrail(projectId: null);

    Assert.True(guardrail.AppliesTo(Guid.NewGuid()));
    Assert.True(guardrail.AppliesTo(null));
  }

  /// <summary>
  /// Ordem 10 poe o bloco logo apos o global (0) e antes do guardrail do papel. E regra de
  /// CONTENCAO: precisa ser lida antes das instrucoes que mandam produzir, nao depois.
  /// </summary>
  [Fact]
  public void Guardrail_ShouldVirAntesDaInstrucaoDoPapel()
  {
    var agent = Agent.Create("ProductOwner", "Product Owner.", Guid.NewGuid());
    agent.AddInstruction("instructions", "PRODUZA OS DOCUMENTOS", order: 50);

    var section = PromptSections.BuildAgentInstructionsSection(agent, form: null, shared: [Guardrail()]);

    Assert.True(
      section.IndexOf(Category, StringComparison.Ordinal)
      < section.IndexOf("PRODUZA OS DOCUMENTOS", StringComparison.Ordinal),
      "O guardrail de escopo tem de aparecer ANTES da instrucao que manda produzir.");
  }

  /// <summary>
  /// O bloco proibe REMOCAO, nao so escrita. O incidente de 10/08/2026 nao foi apenas gravar no
  /// lugar errado: houve `Remove-Item` em repositorio de terceiro, e um guardrail que so falasse
  /// de "onde gravar" nao teria alcancado isso.
  /// </summary>
  [Fact]
  public void Guardrail_ShouldProibirRemocaoTambem()
  {
    var section = PromptSections.BuildAgentInstructionsSection(
      AgentWithForm(), form: null, shared: [Guardrail()]);

    Assert.Contains("NAO remova nem mova arquivo", section);
  }
}
