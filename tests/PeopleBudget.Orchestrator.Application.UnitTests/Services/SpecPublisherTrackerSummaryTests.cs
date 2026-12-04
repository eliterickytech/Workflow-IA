using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Services;

/// <summary>
/// O tracker recebe o RESUMO do refinamento tecnico, nao o pacote SDD.
///
/// <para>Ate aqui cada documento do pacote (spec, plan, tasks, progress) virava um comentario
/// inteiro no Jira, e o tracker ficava com 100% do conteudo dos arquivos. Com o
/// <c>tracker.md</c> no pacote, so ele e publicado, seguido do ponteiro para o pacote
/// completo. O pacote enxuto (M032) nao tem <c>tracker.md</c>: o resumo e montado das secoes de
/// spec, plan e tasks. Pacote antigo, sem nenhum dos dois, continua publicando como antes.</para>
/// </summary>
public class SpecPublisherTrackerSummaryTests
{
  [Theory]
  [InlineData("<!-- arquivo: tecnico.md -->\n# Tecnico - RIC-282\n## Tarefas\n- T01: implementar")]
  [InlineData("# Tecnico - RIC-282\n## Tarefas\n- T01: implementar")]
  public void DocumentoUnico_ShouldPublicarUmComentarioComHistorico(string artifact)
  {
    var comment = Assert.Single(SpecPublisher.BuildTechnicalComments(artifact, "RIC-282", "## Historico oficial"));
    Assert.True(comment.IsSummary);
    Assert.Contains("T01: implementar", comment.Markdown);
    Assert.Contains("Historico oficial", comment.Markdown);
    Assert.DoesNotContain("progress.md", comment.Markdown);
  }
  private const string Issue = "DRHOPERACAO-728";
  private const string History = "## Historico de Revisoes\n\n| Versao |";

  private const string PackageWithSummary = """
    <!-- arquivo: spec.md -->
    # Spec - DRHOPERACAO-728: Liberar ciclo
    RF-01 detalhado que nao pode ir para o tracker.
    <!-- arquivo: plan.md -->
    # Plan - DRHOPERACAO-728: Liberar ciclo
    Contrato completo que nao pode ir para o tracker.
    <!-- arquivo: tasks.md -->
    # Tasks - DRHOPERACAO-728: Liberar ciclo
    <!-- arquivo: progress.md -->
    # Progress - DRHOPERACAO-728: Liberar ciclo
    <!-- arquivo: tracker.md -->
    # Refinamento Tecnico - DRHOPERACAO-728: Liberar ciclo
    ## 1. Resumo tecnico
    O handler desreferencia Email nulo.
    ## 5. Plano de testes DEV
    Ciclo Orcamento - 2022.
    """;

  private const string LegacyPackage = """
    <!-- file: spec.md -->
    # Spec - DRHOPERACAO-728
    corpo da spec
    <!-- file: progress.md -->
    # Progress - DRHOPERACAO-728
    corpo do progress
    """;

  /// <summary>Pacote enxuto (template v3, M032): sem tracker.md; o resumo sai de spec, plan e tasks.</summary>
  private const string LeanPackage = """
    <!-- arquivo: spec.md -->
    # Spec - DRHOPERACAO-728: Liberar ciclo

    **Issue:** DRHOPERACAO-728 · **Autor:** Ricardo · **Data:** 12/10/2026

    ## Resumo Executivo

    O handler desreferencia Email nulo.

    ## Pendencias

    - [PENDENTE: dado DEV - simulacao]
    <!-- arquivo: plan.md -->
    # Plan - DRHOPERACAO-728: Liberar ciclo

    ## Onde alterar

    | Subprojeto | Arquivo | Classe.metodo | O que muda |
    |---|---|---|---|
    | management | `src/Handler.cs` | `Handler.Handle` | trata Email nulo |

    ## Plano de testes DEV

    Ciclo Orcamento - 2022.
    <!-- arquivo: tasks.md -->
    # Tasks - DRHOPERACAO-728: Liberar ciclo

    ## Tarefas

    - T01 - Tratar Email nulo (management; depende de: -): guarda. Aceite: sem excecao.

    ## Definition Of Done

    Texto padrao que nao vai para o tracker.
    <!-- arquivo: progress.md -->
    # Progress - DRHOPERACAO-728: Liberar ciclo

    ## Status das Tarefas

    | T01 | pendente | progresso que nao vai para o tracker |
    """;

  [Fact]
  public void PacoteEnxuto_PublicaUmResumoMontadoDeSpecPlanETasks()
  {
    var comment = Assert.Single(SpecPublisher.BuildTechnicalComments(LeanPackage, Issue, History));

    Assert.True(comment.IsSummary);
    Assert.StartsWith("# Refinamento Tecnico - DRHOPERACAO-728: Liberar ciclo", comment.Markdown);
    Assert.Contains("O handler desreferencia Email nulo.", comment.Markdown);
    Assert.Contains("`Handler.Handle`", comment.Markdown);
    Assert.Contains("Ciclo Orcamento - 2022.", comment.Markdown);
    Assert.Contains("- T01 - Tratar Email nulo", comment.Markdown);
    Assert.Contains(SpecPublisher.BuildPackagePointer(Issue), comment.Markdown);
    Assert.EndsWith(History, comment.Markdown);
  }

  /// <summary>Cabecalho dos documentos, Definition Of Done e progress.md nao vao para o tracker.</summary>
  [Fact]
  public void PacoteEnxuto_DeixaForaTitulosDoneEProgress()
  {
    var markdown = Assert.Single(SpecPublisher.BuildTechnicalComments(LeanPackage, Issue, History)).Markdown;

    Assert.DoesNotContain("# Plan -", markdown);
    Assert.DoesNotContain("# Tasks -", markdown);
    Assert.DoesNotContain("**Autor:**", markdown);
    Assert.DoesNotContain("nao vai para o tracker", markdown);
    Assert.DoesNotContain("Status das Tarefas", markdown);
    Assert.True(markdown.IndexOf("Resumo Executivo", StringComparison.Ordinal)
      < markdown.IndexOf("Onde alterar", StringComparison.Ordinal));
    Assert.True(markdown.IndexOf("Onde alterar", StringComparison.Ordinal)
      < markdown.IndexOf("## Tarefas", StringComparison.Ordinal));
  }

  /// <summary>Plan sem "Onde alterar" e pacote antigo: nao vira resumo montado.</summary>
  [Fact]
  public void ComposeLeanSummary_PlanAntigo_DevolveNull()
  {
    var documents = new[] { ("spec.md", "# Spec - X-1: T\n\n## 1. Resumo Executivo\n\nr"),
      ("plan.md", "# Plan - X-1: T\n\n## 10. Arquivos Previstos\n\n| a |") };

    Assert.Null(SpecPublisher.ComposeLeanSummary(documents, "X-1"));
  }

  /// <summary>A pendencia fica so na spec: o pacote enxuto nao conta a mesma lacuna duas vezes.</summary>
  [Fact]
  public void PacoteEnxuto_ContaCadaPendenciaUmaVez()
    => Assert.Equal(1, SpecPublisher.CountPending(LeanPackage));

  [Fact]
  public void ComResumo_PublicaSoOTrackerMd()
  {
    var comments = SpecPublisher.BuildTechnicalComments(PackageWithSummary, Issue, History);

    var comment = Assert.Single(comments);
    Assert.True(comment.IsSummary);
    Assert.Equal(SpecPublisher.TrackerSummaryKey, comment.Key);
    Assert.Contains("O handler desreferencia Email nulo.", comment.Markdown);
    Assert.Contains("Plano de testes DEV", comment.Markdown);
    Assert.DoesNotContain("nao pode ir para o tracker", comment.Markdown);
  }

  [Fact]
  public void ComResumo_ApontaParaOPacoteCompletoEFechaComOHistorico()
  {
    var comment = Assert.Single(SpecPublisher.BuildTechnicalComments(PackageWithSummary, Issue, History));

    Assert.Contains(SpecPublisher.BuildPackagePointer(Issue), comment.Markdown);
    Assert.Contains($"data/<projeto>/out/{Issue}/", comment.Markdown);
    Assert.EndsWith(History, comment.Markdown);
  }

  [Fact]
  public void SemResumo_MantemUmComentarioPorDocumento_ComOHistoricoNoProgress()
  {
    var comments = SpecPublisher.BuildTechnicalComments(LegacyPackage, Issue, History);

    Assert.Equal(new[] { "spec", "progress" }, comments.Select(c => c.Key).ToArray());
    Assert.DoesNotContain(comments, c => c.IsSummary);
    Assert.EndsWith(History, comments.Single(c => c.Key == "progress").Markdown);
    Assert.DoesNotContain(History, comments.Single(c => c.Key == "spec").Markdown);
  }

  [Theory]
  [InlineData("tracker.md", "tracker")]
  [InlineData("plan.md", "plan")]
  [InlineData("tasks.md", "tasks")]
  [InlineData("progress.md", "progress")]
  [InlineData("spec.md", "spec")]
  public void DocumentKey_ReconheceOResumo(string name, string expected)
    => Assert.Equal(expected, SpecPublisher.DocumentKey(name));

  [Fact]
  public void Indice_ComResumo_NaoListaOsDocumentosComoPublicadosNoTracker()
  {
    var version = new SpecVersion { Major = 2 };

    var index = SpecPublisher.BuildTechnicalIndexWiki(version, "Ricardo", 100, 0, summaryOnly: true);

    Assert.Contains("resumo", index);
    Assert.Contains("Portal", index);
    Assert.DoesNotContain("publicada nos comentários da issue", index);
  }

  [Fact]
  public void Indice_SemResumo_MantemOTextoAntigo()
  {
    var index = SpecPublisher.BuildTechnicalIndexWiki(new SpecVersion { Major = 1 }, "Ricardo", 100, 0);

    Assert.Contains("publicada nos comentários da issue", index);
  }

  [Fact]
  public void ComentarioAntigoDeDocumento_ViraAvisoSemConteudo()
  {
    var notice = SpecPublisher.BuildRetiredDocumentNotice("plan", new SpecVersion { Major = 3 });

    Assert.Contains("plan.md", notice);
    Assert.Contains("v3.0.0", notice);
    Assert.Contains("Portal", notice);
  }
}
