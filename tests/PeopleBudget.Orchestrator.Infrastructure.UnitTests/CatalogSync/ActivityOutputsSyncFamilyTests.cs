using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// A familia que materializa o refinamento em `data/{slug}/out/{ISSUE}/` (RIC-233).
/// </summary>
public class ActivityOutputsSyncFamilyTests
{
  [Fact]
  public async Task DocumentoUnico_ShouldMaterializarTecnicoSemDuplicarLegados()
  {
    TechnicalOf("RIC-999", new SpecDocuments { Technical = "tecnico atual", Spec = "legado", Progress = "legado" });
    var item = Assert.Single(await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("RIC-999")));
    Assert.EndsWith("tecnico.md", item.SourcePath);
    Assert.Equal("tecnico atual", item.DbContent);
  }
  private readonly ISpecRefinementRepository _refinements = Substitute.For<ISpecRefinementRepository>();

  private ActivityOutputsSyncFamily Sut() => new(_refinements);

  private static CatalogSyncActivityContext Activity(string issue)
    => new(TargetRoot: @"C:\repo", Issue: issue, AgentIds: []);

  private void TechnicalOf(string issue, SpecDocuments documents)
    => _refinements.GetByIssueAsync(issue, ESpecRefinementMode.Technical, Arg.Any<CancellationToken>())
      .Returns(new SpecRefinement { IssueKey = issue, Mode = ESpecRefinementMode.Technical, Documents = documents });

  private void BusinessOf(string issue, SpecDocuments documents)
    => _refinements.GetByIssueAsync(issue, ESpecRefinementMode.Business, Arg.Any<CancellationToken>())
      .Returns(new SpecRefinement { IssueKey = issue, Mode = ESpecRefinementMode.Business, Documents = documents });

  /// <summary>
  /// Sem escopo de atividade a familia nao enumera NADA. Uma varredura sem ISSUE
  /// alcancaria o acervo inteiro — 157 atividades — e a familia so faz sentido
  /// materializando uma.
  /// </summary>
  [Fact]
  public async Task SemContextoDeAtividade_ShouldNaoEnumerarNada()
    => Assert.Empty(await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, activity: null));

  [Fact]
  public async Task SemIssueNoContexto_ShouldNaoEnumerarNada()
    => Assert.Empty(await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("  ")));

  /// <summary>Issue sem refinamento nao e erro: e o caso comum de atividade que comeca
  /// sem refinamento previo, e o workflow deve seguir.</summary>
  [Fact]
  public async Task SemRefinamentoNoBanco_ShouldDevolverListaVazia()
  {
    _refinements.GetByIssueAsync(Arg.Any<string>(), Arg.Any<ESpecRefinementMode>(), Arg.Any<CancellationToken>())
      .Returns((SpecRefinement?)null);

    Assert.Empty(await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("RIC-999")));
  }

  [Fact]
  public async Task RefinamentoTecnico_ShouldEnumerarOQuarteto()
  {
    TechnicalOf("RIC-999", new SpecDocuments
    {
      Spec = "conteudo spec", Plan = "conteudo plan",
      Tasks = "conteudo tasks", Progress = "conteudo progress"
    });

    var items = await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("RIC-999"));

    Assert.Equal(4, items.Count);
    Assert.All(items, i => Assert.StartsWith("data/hr-peoplebudget/out/RIC-999/", i.SourcePath));
    Assert.Contains(items, i => i.SourcePath.EndsWith("spec.md"));
    Assert.Contains(items, i => i.SourcePath.EndsWith("progress.md"));
  }

  /// <summary>O refinamento de negocio materializa os dois de requisito (RIC-233).</summary>
  [Fact]
  public async Task RefinamentoDeNegocio_ShouldEnumerarRequisitosECriterios()
  {
    BusinessOf("RIC-998", new SpecDocuments
    {
      RequirementsBdd = "Given ... When ... Then ...",
      AcceptanceCriteria = "- criterio 1"
    });

    var items = await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("RIC-998"));

    Assert.Equal(2, items.Count);
    Assert.Contains(items, i => i.SourcePath.EndsWith("requirements-bdd.md"));
    Assert.Contains(items, i => i.SourcePath.EndsWith("acceptance-criteria.md"));
  }

  [Fact]
  public async Task DocumentoAusente_ShouldNaoVirarArquivoVazio()
  {
    TechnicalOf("RIC-997", new SpecDocuments { Spec = "so a spec", Plan = "   " });

    var items = await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("RIC-997"));

    Assert.Single(items);
    Assert.EndsWith("spec.md", items[0].SourcePath);
  }

  [Fact]
  public async Task Issue_ShouldSerNormalizadaParaMaiuscula()
  {
    TechnicalOf("RIC-996", new SpecDocuments { Spec = "x" });

    var items = await Sut().ScanAsync(@"C:\repo", CatalogSyncScope.System, Activity("ric-996"));

    Assert.Single(items);
    Assert.Contains("/RIC-996/", items[0].SourcePath);
  }

  /// <summary>
  /// A familia e somente projecao. Deixar o disco reescrever o banco transformaria um
  /// ajuste local de implementacao em mudanca de especificacao.
  /// </summary>
  [Fact]
  public async Task Import_ShouldSerNoOp()
    => Assert.False(await Sut().ImportAsync(
      new CatalogSyncItem { Family = "activity-outputs", Key = "k", SourcePath = "p" },
      @"C:\repo", Guid.NewGuid()));

  /// <summary>Artefato de atividade nao e removido por sync: o refinamento pode deixar
  /// de citar um documento sem que o trabalho feito em cima dele suma do disco.</summary>
  [Fact]
  public async Task RemoveOrphan_ShouldSerNoOp()
    => Assert.False(await Sut().RemoveOrphanAsync(
      new CatalogSyncItem { Family = "activity-outputs", Key = "k", SourcePath = "p" }, @"C:\repo"));

  [Fact]
  public async Task Export_SemConteudoNoBanco_ShouldSerNoOp()
    => Assert.False(await Sut().ExportAsync(
      new CatalogSyncItem { Family = "activity-outputs", Key = "k", SourcePath = "p", DbContent = null },
      @"C:\repo", Guid.NewGuid()));

  [Fact]
  public async Task Export_ShouldGravarOArquivoCriandoAPasta()
  {
    var root = Path.Combine(Path.GetTempPath(), $"pb-out-{Guid.NewGuid():N}");
    var item = new CatalogSyncItem
    {
      Family = "activity-outputs",
      Key = "RIC-995/spec",
      SourcePath = "data/hr-peoplebudget/out/RIC-995/spec.md",
      DbContent = "# Spec"
    };

    var ok = await Sut().ExportAsync(item, root, Guid.NewGuid());

    Assert.True(ok);
    Assert.Equal("# Spec", await File.ReadAllTextAsync(Path.Combine(root, "data", "hr-peoplebudget", "out", "RIC-995", "spec.md")));
  }
}

/// <summary>
/// O gatilho da familia tem teste proprio porque e a unica regra aqui cuja violacao
/// apaga trabalho em SILENCIO: um `Apply` reprojeta `DbToFile`
/// em toda familia marcada como `Always`, e o estrago so apareceria num restart da API,
/// longe da mudanca que o causou.
/// </summary>
public class ActivityOutputsFamilyDefaultsTests
{
  [Fact]
  public void Familia_ShouldSerDbToFileEOnActivity()
  {
    Assert.True(CatalogFamilyDefaults.TryGet(ActivityOutputsSyncFamily.FamilyName, out var defaults));

    Assert.Equal(ESyncDirection.DbToFile, defaults.Direction);
    Assert.Equal(ESyncTrigger.OnActivity, defaults.Trigger);
    Assert.NotEqual(ESyncTrigger.Always, defaults.Trigger);
  }

  /// <summary>Em `DbToFile`, conflito NAO vira pendencia: o banco predomina e exporta.
  /// Decisao explicita — o refinamento e a fonte, o arquivo e projecao.</summary>
  [Theory]
  [InlineData(ECatalogDriftKind.DbChanged)]
  [InlineData(ECatalogDriftKind.FileChanged)]
  [InlineData(ECatalogDriftKind.Conflict)]
  public void DriftEmDbToFile_ShouldSempreExportar(ECatalogDriftKind kind)
    => Assert.Equal(
      ECatalogSyncAction.Export,
      CatalogSyncActionPlanner.Plan(kind, ESyncDirection.DbToFile));

  [Fact]
  public void SemDrift_ShouldNaoReescrever()
    => Assert.Equal(
      ECatalogSyncAction.None,
      CatalogSyncActionPlanner.Plan(ECatalogDriftKind.Unchanged, ESyncDirection.DbToFile));
}
