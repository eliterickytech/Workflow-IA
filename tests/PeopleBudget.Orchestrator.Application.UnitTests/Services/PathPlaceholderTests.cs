using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// RIC-233. O agente lia `data/{slug}/out/{ISSUE}/` ao pe da letra e saia procurando: na
/// execucao de 09/08/2026 as QUATRO primeiras voltas do SystemsArchitect foram comandos `ls`
/// atras dessas pastas, a 90 mil tokens cada.
///
/// <para>O que estes testes protegem, alem da substituicao: que ela NAO alcance o gabarito do
/// documento que o agente deve escrever. Cinco dos seis placeholders do prompt
/// (`{chave-da-issue}`, `{titulo}`, `{nn}`, `{texto}`, `{chave}`) vivem no OUTPUT FORMAT e
/// sao instrucao de preenchimento — resolve-los estragaria o prompt.</para>
/// </summary>
public class PathPlaceholderTests
{
  private const string Deliverables = @"C:\Projetos\hr-workflow-ai\data\hr-peoplebudget\out\DRHOPERACAO-53";

  [Fact]
  public void CaminhoComSlugEIssue_ShouldSerResolvido()
  {
    var resolved = PromptSections.ResolvePathPlaceholders(
      "Grave em data/{slug}/out/{ISSUE}/ e leia .ai/{slug}/stack", Deliverables);

    Assert.Equal(
      "Grave em data/hr-peoplebudget/out/DRHOPERACAO-53/ e leia .ai/hr-peoplebudget/stack",
      resolved);
  }

  [Fact]
  public void CaminhoComBarraNormal_ShouldSerResolvido()
  {
    var resolved = PromptSections.ResolvePathPlaceholders(
      "data/{slug}/out/{ISSUE}/", "/srv/app/data/AppMeuRH/out/RIC-42");

    Assert.Equal("data/AppMeuRH/out/RIC-42/", resolved);
  }

  /// <summary>
  /// O caso que justifica os testes existirem. Estes marcadores sao o GABARITO do artefato —
  /// o agente deve escrever a chave real no lugar deles. Substituir aqui trocaria uma
  /// instrucao por um valor e o documento sairia errado.
  /// </summary>
  [Fact]
  public void MarcadoresDeGabarito_ShouldPermanecerIntactos()
  {
    const string template = "# Refinamento Tecnico - {chave-da-issue}\n| {chave} | {texto} | {nn} |";

    Assert.Equal(template, PromptSections.ResolvePathPlaceholders(template, Deliverables));
  }

  [Fact]
  public void SemCaminhoDeEntregas_ShouldDevolverOTextoIntacto()
  {
    const string text = "data/{slug}/out/{ISSUE}/";

    Assert.Equal(text, PromptSections.ResolvePathPlaceholders(text, null));
    Assert.Equal(text, PromptSections.ResolvePathPlaceholders(text, "   "));
  }

  /// <summary>Caminho fora da convencao nao pode gerar substituicao inventada: melhor o
  /// agente procurar do que receber um slug errado com cara de certo.</summary>
  [Theory]
  [InlineData(@"C:\qualquer\pasta")]
  [InlineData(@"C:\data\out")]
  [InlineData("out")]
  public void CaminhoForaDaConvencao_ShouldDeixarOsPlaceholders(string path)
  {
    const string text = "data/{slug}/out/{ISSUE}/";

    Assert.Equal(text, PromptSections.ResolvePathPlaceholders(text, path));
  }

  /// <summary>O nome da pasta `out` aparece uma vez na convencao, mas o caminho absoluto pode
  /// conter outra: ancorar na ULTIMA ocorrencia mantem a leitura certa.</summary>
  [Fact]
  public void CaminhoComOutRepetido_ShouldUsarAUltimaOcorrencia()
  {
    var resolved = PromptSections.ResolvePathPlaceholders(
      "{slug}/{ISSUE}", @"C:\out\build\data\hr-peoplebudget\out\RIC-99");

    Assert.Equal("hr-peoplebudget/RIC-99", resolved);
  }
}
