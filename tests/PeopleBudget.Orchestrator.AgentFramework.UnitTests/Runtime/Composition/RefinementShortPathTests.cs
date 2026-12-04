using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// Caminho curto quando o refinamento ja existe (RIC-233).
///
/// <para>Na execucao de 09/08/2026 o SystemsArchitect gastou 57 voltas e 5,18 milhoes de
/// tokens reescrevendo um refinamento que o proprio prompt informava estar publicado com
/// 100% de entendimento e zero pendencias. O que ele entregou — e o que os steps seguintes
/// consomem — foram tres campos de roteamento.</para>
/// </summary>
public class RefinementShortPathTests
{
  private const string Deliverables = @"C:\repo\data\hr-peoplebudget\out\DRHOPERACAO-53";

  [Fact]
  public void Secao_ShouldApontarOndeOPacoteEsta()
  {
    var section = PromptSections.BuildRefinementReadySection(Deliverables);

    Assert.Contains("REFINAMENTO JA PUBLICADO", section);
    Assert.Contains(Deliverables, section);
  }

  /// <summary>
  /// A regra que o usuario trouxe: os dois documentos duplicam `spec.md` e `plan.md`. Na
  /// pasta da DRHOPERACAO-53 sao 24.727 + 20.201 bytes redundantes contra 10.072 + 8.794 do
  /// pacote que ja dizia o mesmo.
  /// </summary>
  [Fact]
  public void Secao_ShouldProibirOsDocumentosQueDuplicamOPacote()
  {
    var section = PromptSections.BuildRefinementReadySection(Deliverables);

    Assert.Contains("technical-refinement.md", section);
    Assert.Contains("requirements-bdd.md", section);
    Assert.Contains("NAO reescreva o refinamento", section);
  }

  /// <summary>
  /// A branch NAO pode cair fora. O prompt atual diz "e voce quem cria as branches" e o
  /// agente carrega a skill `git-branch-setup`: so ele sabe QUAIS repositorios serao
  /// tocados. O caminho curto corta a redacao do documento, nao a preparacao do terreno —
  /// sem isso o fluxo seguiria para o ExpertDeveloper com os repositorios sem branch.
  /// </summary>
  [Fact]
  public void Secao_ShouldManterAPreparacaoDasBranches()
  {
    var section = PromptSections.BuildRefinementReadySection(Deliverables);

    Assert.Contains("branches", section);
  }

  /// <summary>Se o pacote NAO cobrir a demanda, o agente precisa saber que dizer isso e um
  /// caminho legitimo — senao ele valida por obediencia e o fluxo segue com refinamento
  /// insuficiente.</summary>
  [Fact]
  public void Secao_ShouldPermitirContestarAAderencia()
  {
    var section = PromptSections.BuildRefinementReadySection(Deliverables);

    Assert.Contains("se NAO cobrir", section);
  }

  /// <summary>Sem workspace resolvido a secao ainda vale: a ordem de nao reescrever independe
  /// de saber o caminho exato.</summary>
  [Fact]
  public void SemCaminho_ShouldSeguirValendoComTextoGenerico()
  {
    var section = PromptSections.BuildRefinementReadySection(null);

    Assert.Contains("REFINAMENTO JA PUBLICADO", section);
    Assert.Contains("pasta de entregas", section);
  }
}
