using Microsoft.Extensions.Logging;
using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;

namespace PeopleBudget.Orchestrator.Application.UnitTests.CatalogSync;

/// <summary>
/// RIC-178: o gate ArtifactsSynced e DERIVADO do run FileToDb — marcado apenas
/// quando o run fecha limpo (sem "skipped"); sujo nao marca e devolve o motivo;
/// gate ja marcado dispensa o run; lock ocupado degrada com o erro como motivo.
/// </summary>
public class SyncActivityArtifactsCommandHandlerTests
{
  private static readonly Guid Actor = Guid.NewGuid();
  private static readonly Guid SubProjectId = Guid.NewGuid();
  private static readonly CatalogSyncScope Scope = new(Actor, Guid.NewGuid());

  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly ICatalogSyncService _sync = Substitute.For<ICatalogSyncService>();
  private readonly IRagIndexingQueue _ragQueue = Substitute.For<IRagIndexingQueue>();
  private readonly ILogger<SyncActivityArtifactsCommandHandler> _logger =
    Substitute.For<ILogger<SyncActivityArtifactsCommandHandler>>();

  private SyncActivityArtifactsCommandHandler NewHandler()
    => new(_activities, _sync, _ragQueue, _logger);

  private static ActivityAggregate MaterializedActivity()
  {
    var activity = ActivityAggregate.Create(
      "RIC-178", "t", "d", "s", WorkflowId.CreateNew(), Guid.NewGuid(), new[] { SubProjectId }, Actor, 3m);
    activity.MarkSubProjectMaterialized(SubProjectId, @"C:\repos\ui", Actor);
    return activity;
  }

  private static CatalogSyncRunResult Run(params (string Key, string Action)[] items)
    => new(Guid.NewGuid(), ECatalogSyncMode.Apply, true,
      items.Select(i => new CatalogSyncItemResult("memory", i.Key, ECatalogDriftKind.FileChanged, i.Action)).ToList(),
      new Dictionary<string, int>());

  [Fact]
  public async Task CleanRun_MarksGate_AndEnqueuesRag()
  {
    var activity = MaterializedActivity();
    _activities.GetByCodeAsync("RIC-178", Arg.Any<CancellationToken>()).Returns(activity);
    _sync.RunAsync(ECatalogSyncMode.Apply, Actor, Scope, ESyncDirection.FileToDb, null, Arg.Any<CancellationToken>())
      .Returns(Run(("m1", "import"), ("m2", "none")));

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("RIC-178", Actor, Scope), CancellationToken.None);

    Assert.True(result.GateMarked);
    Assert.Equal(1, result.Imported);
    Assert.True(activity.ArtifactsSynced);
    await _activities.Received(1).UpdateAsync(activity, Arg.Any<CancellationToken>());
    await _ragQueue.Received(1).EnqueueAsync(
      Arg.Is<RagIndexingJob>(j => j.SubProjectId == SubProjectId && j.Issue == "RIC-178"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task RunWithSkipped_DoesNotMark_AndListsItems()
  {
    var activity = MaterializedActivity();
    _activities.GetByCodeAsync("RIC-178", Arg.Any<CancellationToken>()).Returns(activity);
    _sync.RunAsync(ECatalogSyncMode.Apply, Actor, Scope, ESyncDirection.FileToDb, null, Arg.Any<CancellationToken>())
      .Returns(Run(("m1", "import"), ("m2", "skipped")));

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("RIC-178", Actor, Scope), CancellationToken.None);

    Assert.False(result.GateMarked);
    Assert.False(activity.ArtifactsSynced);
    Assert.Contains("memory/m2", result.SkippedItems);
    Assert.NotNull(result.Reason);
    await _activities.DidNotReceive().UpdateAsync(Arg.Any<ActivityAggregate>(), Arg.Any<CancellationToken>());
    await _ragQueue.DidNotReceive().EnqueueAsync(Arg.Any<RagIndexingJob>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task AlreadyMarked_SkipsRun()
  {
    var activity = MaterializedActivity();
    activity.MarkArtifactsSynced(Actor);
    _activities.GetByCodeAsync("RIC-178", Arg.Any<CancellationToken>()).Returns(activity);

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("RIC-178", Actor, Scope), CancellationToken.None);

    Assert.True(result.GateMarked);
    await _sync.DidNotReceive().RunAsync(
      Arg.Any<ECatalogSyncMode>(), Arg.Any<Guid>(), Arg.Any<CatalogSyncScope>(),
      Arg.Any<ESyncDirection?>(), Arg.Any<CatalogSyncActivityContext?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task MissingActivity_ReturnsReason()
  {
    _activities.GetByCodeAsync("SEM", Arg.Any<CancellationToken>()).Returns((ActivityAggregate?)null);

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("SEM", Actor, Scope), CancellationToken.None);

    Assert.False(result.GateMarked);
    Assert.Contains("nao encontrada", result.Reason);
  }

  [Fact]
  public async Task LockBusy_DoesNotMark_AndReturnsReason()
  {
    var activity = MaterializedActivity();
    _activities.GetByCodeAsync("RIC-178", Arg.Any<CancellationToken>()).Returns(activity);
    _sync.RunAsync(ECatalogSyncMode.Apply, Actor, Scope, ESyncDirection.FileToDb, null, Arg.Any<CancellationToken>())
      .Returns<Task<CatalogSyncRunResult>>(_ => throw new InvalidOperationException("lock ocupado"));

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("RIC-178", Actor, Scope), CancellationToken.None);

    Assert.False(result.GateMarked);
    Assert.Equal("lock ocupado", result.Reason);
    Assert.False(activity.ArtifactsSynced);
  }

  [Fact]
  public async Task RepoUnavailable_DoesNotMark()
  {
    var activity = MaterializedActivity();
    _activities.GetByCodeAsync("RIC-178", Arg.Any<CancellationToken>()).Returns(activity);
    _sync.RunAsync(ECatalogSyncMode.Apply, Actor, Scope, ESyncDirection.FileToDb, null, Arg.Any<CancellationToken>())
      .Returns(new CatalogSyncRunResult(Guid.NewGuid(), ECatalogSyncMode.Apply, false,
        Array.Empty<CatalogSyncItemResult>(), new Dictionary<string, int>()));

    var result = await NewHandler().Handle(new SyncActivityArtifactsCommand("RIC-178", Actor, Scope), CancellationToken.None);

    Assert.False(result.GateMarked);
    Assert.Contains("indisponivel", result.Reason);
  }
}
