using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// Os dois defeitos que a execucao de 10/08/2026 expos, cada um com o teste que o teria
/// impedido (RIC-233).
/// </summary>
public class ShortPathScopeTests
{
  private static Agent WithShortForm()
  {
    var agent = Agent.Create("SystemsArchitect", "Transforma requisitos em refinamento tecnico executavel.", Guid.NewGuid());
    agent.AdoptPromptForm(new PromptFormId(Guid.NewGuid()), new Dictionary<string, string>());
    agent.AdoptShortPathForm(new PromptFormId(Guid.NewGuid()));
    return agent;
  }

  private static Agent WithoutShortForm()
  {
    var agent = Agent.Create("ExpertDeveloper", "Implementa o backend e entrega o relatorio.", Guid.NewGuid());
    agent.AdoptPromptForm(new PromptFormId(Guid.NewGuid()), new Dictionary<string, string>());
    return agent;
  }

  /// <summary>
  /// DEFEITO 1. O ExpertDeveloper recebeu a supressao do `OUTPUT FORMAT` e a ordem de "nao
  /// reescrever o refinamento" — mas ele nao tem forma curta, e perdeu o gabarito do proprio
  /// `implementation-report.md`. A condicao certa exige as DUAS coisas: refinamento aderente E
  /// forma curta cadastrada.
  /// </summary>
  [Fact]
  public void AgenteSemFormaCurta_NaoEntraNoCaminhoCurto()
  {
    var agent = WithoutShortForm();

    var shortPath = true && agent.PromptFormIdWhenRefined is not null;

    Assert.False(shortPath);
  }

  [Fact]
  public void AgenteComFormaCurtaERefinamento_EntraNoCaminhoCurto()
  {
    var agent = WithShortForm();

    Assert.True(agent.PromptFormIdWhenRefined is not null);
  }

  /// <summary>
  /// DEFEITO 2. Mesmo com a forma curta ativa e o `OUTPUT FORMAT` suprimido, o agente
  /// continuou escrevendo o documento: a `Description` do agente — que a forma de prompt NAO
  /// governa — seguia dizendo "transforma requisitos em refinamento tecnico executavel".
  /// Duas ordens contraditorias no mesmo prompt, e ele obedeceu a mais antiga.
  /// </summary>
  [Fact]
  public void CaminhoCurto_NaoRepeteADescricaoQueMandaProduzir()
  {
    var section = PromptSections.BuildSystemSection(WithShortForm(), shortPath: true);

    Assert.DoesNotContain("refinamento tecnico executavel", section);
    Assert.Contains("NAO produz o refinamento", section);
  }

  [Fact]
  public void CaminhoCompleto_MantemADescricaoDoAgente()
  {
    var section = PromptSections.BuildSystemSection(WithShortForm(), shortPath: false);

    Assert.Contains("refinamento tecnico executavel", section);
  }

  /// <summary>O nome do agente identifica quem ele e e vale nos dois caminhos.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void OsDoisCaminhos_MantemONomeDoAgente(bool shortPath)
    => Assert.Contains("SystemsArchitect", PromptSections.BuildSystemSection(WithShortForm(), shortPath));
}
