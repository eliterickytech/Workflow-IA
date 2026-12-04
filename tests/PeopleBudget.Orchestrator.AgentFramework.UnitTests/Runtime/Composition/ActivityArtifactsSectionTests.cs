using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Composition;

/// <summary>
/// Inventario da pasta da atividade no prompt (RIC-233, T09).
///
/// <para>Tres das 57 voltas do SystemsArchitect em 09/08/2026 foram `ls`, `ls -la` e
/// `wc -l *.md` — a 90 mil tokens cada, para obter nomes e tamanhos. No prompt a mesma lista
/// custa ~200 tokens e vai cacheada.</para>
/// </summary>
public class ActivityArtifactsSectionTests
{
  private const string Path = @"C:\repo\data\hr-peoplebudget\out\DRHOPERACAO-53";

  private static ActivityArtifacts Some(int count, int total = 0)
    => new(
      Enumerable.Range(1, count).Select(i => new ActivityArtifactEntry($"doc{i}.md", i * 1000)).ToList(),
      total == 0 ? count : total);

  [Fact]
  public void ComArquivos_ShouldListarNomeETamanho()
  {
    var section = PromptSections.BuildActivityArtifactsSection(Path, Some(2));

    Assert.Contains("ARTEFATOS DA ATIVIDADE", section);
    Assert.Contains("doc1.md", section);
    Assert.Contains("doc2.md", section);
    Assert.Contains("bytes", section);
  }

  /// <summary>O objetivo da secao e o agente NAO listar a pasta — se o texto nao disser isso,
  /// ele lista por habito e as tres voltas continuam sendo gastas.</summary>
  [Fact]
  public void ComArquivos_ShouldDizerQueNaoPrecisaListarAPasta()
    => Assert.Contains("nao precisa listar a pasta", PromptSections.BuildActivityArtifactsSection(Path, Some(3)));

  /// <summary>
  /// O cuidado que a tarefa exigiu: lista cortada em silencio faz o agente concluir que viu
  /// tudo e parar de procurar o que falta — seria trocar tres voltas por um erro pior.
  /// </summary>
  [Fact]
  public void ListaCortada_ShouldAnunciarOQueFicouDeFora()
  {
    var section = PromptSections.BuildActivityArtifactsSection(Path, Some(2, total: 7));

    Assert.Contains("mais 5 arquivo(s) NAO listado(s)", section);
  }

  [Fact]
  public void ListaCompleta_ShouldNaoAnunciarCorte()
    => Assert.DoesNotContain("NAO listado", PromptSections.BuildActivityArtifactsSection(Path, Some(3)));

  /// <summary>Pasta vazia nao vira secao: uma secao dizendo "nao ha nada" gasta tokens para
  /// nao informar nada.</summary>
  [Fact]
  public void SemArquivos_ShouldNaoEmitirSecao()
    => Assert.Empty(PromptSections.BuildActivityArtifactsSection(Path, ActivityArtifacts.Empty));
}
