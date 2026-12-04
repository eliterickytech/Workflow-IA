using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-63/RIC-176: store operacional do sincronizador - lock single-flight POR
/// ESCOPO (userId, projectId), status mesclado por familia e historico de runs
/// gravado aberto e fechado depois, com mongod real.
/// </summary>
[Collection("mongo")]
public class MongoCatalogSyncStoreTests
{
  private static readonly CatalogSyncScope ScopeA = new(Guid.NewGuid(), Guid.NewGuid());
  private static readonly CatalogSyncScope ScopeB = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoCatalogSyncStore _store;

  public MongoCatalogSyncStoreTests(MongoFixture fixture)
  {
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _store = new MongoCatalogSyncStore(fixture.Database);
  }

  [Fact]
  public async Task Lock_IsMutuallyExclusive_AndReleasable()
  {
    Assert.True(await _store.TryAcquireLockAsync(ScopeA, "A", TimeSpan.FromMinutes(5)));
    Assert.False(await _store.TryAcquireLockAsync(ScopeA, "B", TimeSpan.FromMinutes(5)));

    await _store.ReleaseLockAsync(ScopeA, "A");

    Assert.True(await _store.TryAcquireLockAsync(ScopeA, "B", TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public async Task Lock_IsPerScope_ParallelScopesDoNotBlock()
  {
    Assert.True(await _store.TryAcquireLockAsync(ScopeA, "A", TimeSpan.FromMinutes(5)));
    Assert.True(await _store.TryAcquireLockAsync(ScopeB, "B", TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public async Task Lock_Expired_CanBeTakenOver()
  {
    Assert.True(await _store.TryAcquireLockAsync(ScopeA, "A", TimeSpan.FromSeconds(-1)));
    Assert.True(await _store.TryAcquireLockAsync(ScopeA, "B", TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public async Task ReleaseLock_OnlyByHolder()
  {
    await _store.TryAcquireLockAsync(ScopeA, "A", TimeSpan.FromMinutes(5));

    await _store.ReleaseLockAsync(ScopeA, "B");

    Assert.False(await _store.TryAcquireLockAsync(ScopeA, "C", TimeSpan.FromMinutes(5)));
  }

  [Fact]
  public async Task Status_RoundTrips_PerScope()
  {
    var familyId = Guid.NewGuid();
    var at = new DateTime(2026, 7, 11, 9, 0, 0, DateTimeKind.Utc);
    await _store.SaveStatusAsync(ScopeA, new[]
    {
      new CatalogFamilyStatusDocument { FamilyId = familyId, AggregateHash = "h", TotalCount = 10, DriftCount = 2, LastScannedAt = at }
    }, at);

    var stateA = await _store.GetStateAsync(ScopeA);
    var stateB = await _store.GetStateAsync(ScopeB);

    Assert.Equal(at, stateA.LastSyncAt);
    Assert.Single(stateA.Families);
    Assert.Equal(familyId, stateA.Families[0].FamilyId);
    Assert.Equal(2, stateA.Families[0].DriftCount);
    Assert.Empty(stateB.Families);
  }

  [Fact]
  public async Task Status_MergesByFamily_PreservingOthers()
  {
    var skills = Guid.NewGuid();
    var memory = Guid.NewGuid();
    var t0 = DateTime.UtcNow.AddMinutes(-10);
    await _store.SaveStatusAsync(ScopeA, new[]
    {
      new CatalogFamilyStatusDocument { FamilyId = skills, AggregateHash = "s1", TotalCount = 5, DriftCount = 1, LastScannedAt = t0 },
      new CatalogFamilyStatusDocument { FamilyId = memory, AggregateHash = "m1", TotalCount = 3, DriftCount = 0, LastScannedAt = t0 }
    }, t0);

    var t1 = DateTime.UtcNow;
    await _store.SaveStatusAsync(ScopeA, new[]
    {
      new CatalogFamilyStatusDocument { FamilyId = skills, AggregateHash = "s2", TotalCount = 6, DriftCount = 0, LastScannedAt = t1 }
    }, t1);

    var state = await _store.GetStateAsync(ScopeA);

    Assert.Equal(2, state.Families.Count);
    Assert.Equal("s2", state.Families.Single(f => f.FamilyId == skills).AggregateHash);
    Assert.Equal("m1", state.Families.Single(f => f.FamilyId == memory).AggregateHash);
  }

  [Fact]
  public async Task Runs_StartOpen_ThenComplete()
  {
    var runId = Guid.NewGuid();
    await _store.StartRunAsync(new CatalogSyncRunDocument
    {
      Id = runId,
      UserId = ScopeA.UserId,
      ProjectId = ScopeA.ProjectId,
      Mode = ECatalogSyncMode.Apply,
      StartedAt = DateTime.UtcNow,
      ExecutedBy = ScopeA.UserId
    });

    var open = (await _store.RecentRunsAsync(1)).Single();
    Assert.Null(open.FinishedAt);
    Assert.Empty(open.Items);

    var finishedAt = DateTime.UtcNow;
    await _store.CompleteRunAsync(runId, new[]
    {
      new CatalogRunItemDocument { FamilyId = Guid.NewGuid(), ItemKey = "k", Kind = ECatalogDriftKind.FileChanged, Action = "export" }
    }, finishedAt);

    var closed = (await _store.RecentRunsAsync(1)).Single();
    Assert.NotNull(closed.FinishedAt);
    Assert.Single(closed.Items);
    Assert.Equal("export", closed.Items[0].Action);
  }

  [Fact]
  public async Task Runs_ListRecent_OrderedByStart()
  {
    await _store.StartRunAsync(new CatalogSyncRunDocument
    {
      Id = Guid.NewGuid(),
      Mode = ECatalogSyncMode.DryRun,
      StartedAt = DateTime.UtcNow.AddMinutes(-5)
    });
    var latestId = Guid.NewGuid();
    await _store.StartRunAsync(new CatalogSyncRunDocument
    {
      Id = latestId,
      Mode = ECatalogSyncMode.Apply,
      StartedAt = DateTime.UtcNow
    });

    var recent = await _store.RecentRunsAsync(1);

    Assert.Single(recent);
    Assert.Equal(latestId, recent[0].Id);
    Assert.Equal(ECatalogSyncMode.Apply, recent[0].Mode);
  }
}
