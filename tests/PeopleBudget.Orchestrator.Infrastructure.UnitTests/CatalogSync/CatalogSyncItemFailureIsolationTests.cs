using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-252: um item defeituoso e resultado, nao fim de execucao.
///
/// <para>O que precisa ficar provado: quando <c>ImportAsync</c> de UM item estoura, o run
/// segue nos demais, fecha e grava status. Antes disso o <c>foreach</c> morria na primeira
/// excecao — em 18/08/2026 um E11000 numa memoria congelou o catalogo INTEIRO por dias, e a
/// unica pista era uma stack no log do worker.</para>
/// </summary>
[Collection("mongo")]
public class CatalogSyncItemFailureIsolationTests
{
  private static readonly CatalogSyncScope Scope = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoFixture _fixture;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly CanonicalContentHasher _hasher = new();

  public CatalogSyncItemFailureIsolationTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _families = new MongoCatalogFamilyRepository(fixture.Database);
  }

  private async Task<CatalogSyncService> BuildServiceAsync(ExplodingFamily family)
  {
    await _families.AddAsync(CatalogFamily.Create(
      family.Family, "Familia de teste", ESyncDirection.FileToDb, ESyncTrigger.Always, Guid.NewGuid()));

    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai"));

    return new CatalogSyncService(
      new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root })),
      _hasher,
      new MongoCatalogSyncStore(_fixture.Database),
      _families,
      new ICatalogSyncFamily[] { family },
      NullLogger<CatalogSyncService>.Instance);
  }

  [Fact]
  public async Task Apply_KeepsGoing_WhenOneItemThrows()
  {
    var family = new ExplodingFamily(explodingKey: "quebrado");
    var service = await BuildServiceAsync(family);

    var result = await service.RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

    Assert.Equal(3, result.Items.Count);
    Assert.Equal("failed", result.Items.Single(i => i.Key == "quebrado").Action);
    Assert.All(
      result.Items.Where(i => i.Key != "quebrado"),
      i => Assert.NotEqual("failed", i.Action));
    Assert.Equal(new[] { "antes", "quebrado", "depois" }, family.Attempted);
  }

  [Fact]
  public async Task Apply_ClosesRunAndSavesStatus_EvenWithFailingItem()
  {
    var service = await BuildServiceAsync(new ExplodingFamily(explodingKey: "quebrado"));
    var store = new MongoCatalogSyncStore(_fixture.Database);

    var result = await service.RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

    Assert.True(result.RepoAvailable);

    var run = (await store.RecentRunsAsync(10)).Single(r => r.Id == result.RunId);
    Assert.NotNull(run.FinishedAt);
    Assert.Equal(3, run.Items.Count);

    var state = await store.GetStateAsync(Scope);
    Assert.Contains(state.Families, f => f.TotalCount == 3);
  }

  /// <summary>Familia com tres itens novos, um deles programado para estourar no import.</summary>
  private sealed class ExplodingFamily(string explodingKey) : ICatalogSyncFamily
  {
    public List<string> Attempted { get; } = new();

    public string Family => "explosiva";

    public Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(
      string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<CatalogSyncItem>>(new[] { "antes", explodingKey, "depois" }
        .Select(key => new CatalogSyncItem
        {
          Family = Family,
          Key = key,
          SourcePath = $"data/{key}.md",
          FileContent = $"conteudo de {key}",
          DbContent = null,
          BaselineHash = null
        })
        .ToArray());

    public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
    {
      Attempted.Add(item.Key);
      if (item.Key == explodingKey)
        throw new InvalidOperationException($"E11000 simulado em {item.Key}");
      return Task.FromResult(true);
    }

    public Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
      => Task.FromResult(false);
  }
}
