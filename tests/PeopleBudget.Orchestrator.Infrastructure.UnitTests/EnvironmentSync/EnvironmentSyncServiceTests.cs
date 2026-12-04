using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.EnvironmentSync;

/// <summary>RIC-197: orquestracao do EnvironmentSyncService — status por processo,
/// falha isolada nao aborta os demais (RNF-05), progresso por item (N de M) emitido
/// e persistencia do controle.</summary>
public class EnvironmentSyncServiceTests
{
  private sealed class StubRunner : ISyncProcessRunner
  {
    private readonly Func<SyncContext, Task<SyncProcessOutcome>> _run;
    public string Key { get; }
    public StubRunner(string key, Func<SyncContext, Task<SyncProcessOutcome>> run)
    {
      Key = key;
      _run = run;
    }
    public Task<SyncProcessOutcome> RunAsync(SyncContext ctx, CancellationToken ct) => _run(ctx);
  }

  private readonly IUserSyncControlRepository _controls = Substitute.For<IUserSyncControlRepository>();
  private readonly IUserLlmGrants _grants = Substitute.For<IUserLlmGrants>();
  private readonly IRepoRootResolver _repoRoot = Substitute.For<IRepoRootResolver>();
  private readonly Application.Interfaces.Capabilities.IUserCapabilityProfileResolver _capabilities =
    Substitute.For<Application.Interfaces.Capabilities.IUserCapabilityProfileResolver>();

  public EnvironmentSyncServiceTests()
  {
    _repoRoot.Resolve().Returns("C:/fake-root");
    _grants.ForUserAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(new List<LlmGrant> { new(AiProviderId.CreateNew(), "anthropic", "claude") });
    _controls.GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns((UserSyncControl?)null);
    _capabilities.ResolveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns(UserCapabilityProfile.Empty);
  }

  private EnvironmentSyncService NewService(params ISyncProcessRunner[] runners)
    => new(_controls, _grants, _repoRoot, runners, _capabilities, NullLogger<EnvironmentSyncService>.Instance);

  private static StubRunner Ok(string key, params string[] paths)
    => new(key, _ => Task.FromResult(new SyncProcessOutcome(ESyncStatus.Completed, "hash-" + key, paths)));

  [Fact]
  public async Task UnifiedReadSharesEnvironmentInspectionWithCatalogAndDoesNotWrite()
  {
    var hasher = new CanonicalContentHasher(); var inspection = new CatalogReadInspection(hasher);
    var family = Substitute.For<ICatalogSyncFamily>(); family.Family.Returns("catalog-files");
    family.ScanAsync(Arg.Any<string>(), Arg.Any<Application.Models.CatalogSync.CatalogSyncScope>(), null, Arg.Any<CancellationToken>())
      .Returns(new List<CatalogSyncItem> { new() { Family = "catalog-files", Key = "one", SourcePath = "one.md", FileContent = "old", DbContent = "new" } });
    var catalog = Substitute.For<Application.Interfaces.CatalogSync.ICatalogSyncService>();
    catalog.GetStatusAsync(Arg.Any<Application.Models.CatalogSync.CatalogSyncScope>(), Arg.Any<CancellationToken>()).Returns(async call => {
      await inspection.ScanAsync(family, "C:/fake-root", call.Arg<Application.Models.CatalogSync.CatalogSyncScope>(), default);
      return new Application.Models.CatalogSync.CatalogSyncStatus(true, DateTime.UtcNow, [new("catalog-files", "hash", 1, 1)]);
    });
    var runner = new CatalogFamilyDelegatingRunner([family], hasher, "catalog-files", "catalog-files");
    var service = new EnvironmentSyncService(_controls, _grants, _repoRoot, [runner], _capabilities, NullLogger<EnvironmentSyncService>.Instance, inspection, catalog);
    var result = await service.GetStateAsync(Guid.NewGuid(), Guid.NewGuid(), includeCatalog: true);
    Assert.NotNull(result.Catalog); Assert.Equal(1, result.Processes.Single(p => p.Key == "catalog-files").DriftCount);
    await family.Received(1).ScanAsync(Arg.Any<string>(), Arg.Any<Application.Models.CatalogSync.CatalogSyncScope>(), null, Arg.Any<CancellationToken>());
    await _controls.DidNotReceiveWithAnyArgs().SaveAsync(default!, default);
  }

  [Fact]
  public async Task UnifiedCatalogFailurePreservesEnvironmentAndDoesNotPretendSuccess()
  {
    var catalog = Substitute.For<Application.Interfaces.CatalogSync.ICatalogSyncService>();
    catalog.GetStatusAsync(Arg.Any<Application.Models.CatalogSync.CatalogSyncScope>(), Arg.Any<CancellationToken>())
      .Returns<Task<Application.Models.CatalogSync.CatalogSyncStatus>>(_ => throw new IOException("unavailable"));
    var service = new EnvironmentSyncService(_controls, _grants, _repoRoot, [], _capabilities, NullLogger<EnvironmentSyncService>.Instance, catalog: catalog);
    var result = await service.GetStateAsync(Guid.NewGuid(), Guid.NewGuid(), includeCatalog: true);
    Assert.NotEmpty(result.Processes); Assert.Null(result.Catalog); Assert.NotNull(result.CatalogError);
    Assert.False(result.AllCompleted);
  }

  [Fact]
  public async Task GetState_for_new_user_returns_full_catalog_pending()
  {
    var state = await NewService().GetStateAsync(Guid.NewGuid(), Guid.NewGuid());

    Assert.Equal(EnvironmentSyncCatalog.Definitions.Count, state.Processes.Count)
;
    Assert.All(state.Processes, p => Assert.Equal(nameof(ESyncStatus.Pending), p.Status));
    Assert.False(state.AllCompleted);
    Assert.Null(state.UpdatedAt);
  }

  [Fact]
  public async Task GetState_recovers_abandoned_running_process_without_writing()
  {
    var user = Guid.NewGuid();
    var project = Guid.NewGuid();
    var control = UserSyncControl.Create(user, project);
    control.UpsertCatalog(EnvironmentSyncCatalog.Definitions.Select(d => (d.Key, d.DisplayName, d.Description, d.ToolTip)));
    control.GetProcess(EnvironmentSyncCatalog.CatalogFiles)!.MarkRunning();
    _controls.GetAsync(user, project, Arg.Any<CancellationToken>()).Returns(control);

    var state = await NewService().GetStateAsync(user, project);

    var recovered = state.Processes.Single(p => p.Key == EnvironmentSyncCatalog.CatalogFiles);
    Assert.Equal("Pending", recovered.Status);
    Assert.Contains("interrompida", recovered.Error);
    Assert.Equal(ESyncStatus.Running, control.GetProcess(EnvironmentSyncCatalog.CatalogFiles)!.Status);
    await _controls.DidNotReceive().SaveAsync(Arg.Any<UserSyncControl>(), Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Run_persists_pending_with_independent_token_when_connection_is_canceled(bool cancelOnFirstProgress)
  {
    using var cancellation = new CancellationTokenSource();
    var saved = new List<(ESyncStatus Status, bool Canceled)>();
    _controls.SaveAsync(Arg.Any<UserSyncControl>(), Arg.Any<CancellationToken>())
      .Returns(call =>
      {
        saved.Add((call.Arg<UserSyncControl>().GetProcess(EnvironmentSyncCatalog.CatalogFiles)!.Status,
          call.Arg<CancellationToken>().IsCancellationRequested));
        return Task.CompletedTask;
      });
    var runner = new StubRunner(EnvironmentSyncCatalog.CatalogFiles, _ =>
    {
      cancellation.Cancel();
      throw new OperationCanceledException(cancellation.Token);
    });

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NewService(runner).RunAsync(
      Guid.NewGuid(), Guid.NewGuid(), runner.Key,
      _ =>
      {
        if (cancelOnFirstProgress)
        {
          cancellation.Cancel();
          throw new OperationCanceledException(cancellation.Token);
        }
        return Task.CompletedTask;
      }, cancellation.Token));

    Assert.Equal(new[] { (ESyncStatus.Running, false), (ESyncStatus.Pending, false) }, saved);
  }

  [Fact]
  public async Task Run_rejects_concurrent_run_and_releases_scope_after_cancellation()
  {
    var user = Guid.NewGuid();
    var project = Guid.NewGuid();
    UserSyncControl? persisted = null;
    _controls.SaveAsync(Arg.Any<UserSyncControl>(), Arg.Any<CancellationToken>()).Returns(call =>
    {
      persisted = call.Arg<UserSyncControl>();
      return Task.CompletedTask;
    });
    _controls.GetAsync(user, project, Arg.Any<CancellationToken>()).Returns(_ => persisted);
    var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var runner = new StubRunner(EnvironmentSyncCatalog.CatalogFiles, async _ =>
    {
      entered.SetResult();
      await release.Task;
      throw new OperationCanceledException();
    });
    var running = NewService(runner).RunAsync(user, project, runner.Key);
    await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    try
    {
      var active = await NewService().GetStateAsync(user, project);
      Assert.Equal("Running", active.Processes.Single(p => p.Key == runner.Key).Status);
      var error = await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(
        () => NewService(runner).RunAsync(user, project, runner.Key));
      Assert.Contains("andamento", error.Message);
    }
    finally
    {
      release.SetResult();
      await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
    }
    var retried = await NewService(Ok(runner.Key)).RunAsync(user, project, runner.Key);
    Assert.Equal("Completed", retried.Processes.Single(p => p.Key == runner.Key).Status);
  }

  [Fact]
  public async Task GetStateChecksCurrentContentWithoutWritingOrChangingLastSync()
  {
    var user = Guid.NewGuid();
    var project = Guid.NewGuid();
    var control = UserSyncControl.Create(user, project);
    control.UpsertCatalog(EnvironmentSyncCatalog.Definitions.Select(d => (d.Key, d.DisplayName, d.Description, d.ToolTip)));
    control.GetProcess(EnvironmentSyncCatalog.Templates)!.MarkCompleted("old-hash", ["template.md"]);
    var originalDate = control.UpdatedAt;
    _controls.GetAsync(user, project, Arg.Any<CancellationToken>()).Returns(control);
    var family = Substitute.For<ICatalogSyncFamily>();
    family.Family.Returns("templates");
    family.ScanAsync(Arg.Any<string>(), Arg.Any<Application.Models.CatalogSync.CatalogSyncScope>(), null, Arg.Any<CancellationToken>())
      .Returns(new List<CatalogSyncItem> {
        new() { Family = "templates", Key = "t", SourcePath = "template.md", FileContent = "antigo", DbContent = "novo" } });
    var runner = new CatalogFamilyDelegatingRunner([family], new CanonicalContentHasher(), EnvironmentSyncCatalog.Templates, "templates");
    var service = NewService(runner);
    var first = await service.GetStateAsync(user, project);
    var second = await service.GetStateAsync(user, project);
    Assert.Equal(originalDate, first.UpdatedAt);
    Assert.Equal(originalDate, second.UpdatedAt);
    Assert.Equal("Pending", first.Processes.Single(p => p.Key == runner.Key).Status);
    Assert.Equal(ESyncStatus.Completed, control.GetProcess(runner.Key)!.Status);
    Assert.False(first.AllCompleted);
    await _controls.DidNotReceive().SaveAsync(Arg.Any<UserSyncControl>(), Arg.Any<CancellationToken>());
    await family.DidNotReceive().ExportAsync(Arg.Any<CatalogSyncItem>(), Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    await family.Received(2).ScanAsync(Arg.Any<string>(), Arg.Is<Application.Models.CatalogSync.CatalogSyncScope>(s => s.ReadOnly && s.ProjectId == project), null, Arg.Any<CancellationToken>());
  }

  /// <summary>RIC-201: quando o perfil muda (ex.: troca de tracker), o alvo que o
  /// processo escreveu na execucao anterior e que nao esta mais na lista atual e
  /// REMOVIDO do workspace — e o que impede a skill do provider antigo de ficar
  /// para tras. O alvo atual e preservado.</summary>
  [Fact]
  public async Task Run_removes_targets_that_are_no_longer_applicable()
  {
    var root = Directory.CreateDirectory(
      Path.Combine(Path.GetTempPath(), $"pb-sync-{Guid.NewGuid():N}")).FullName;
    _repoRoot.Resolve().Returns(root);

    UserSyncControl? persisted = null;
    await _controls.SaveAsync(Arg.Do<UserSyncControl>(c => persisted = c), Arg.Any<CancellationToken>());
    _controls.GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
      .Returns(_ => persisted);

    var userId = Guid.NewGuid();
    var projectId = Guid.NewGuid();
    const string oldTarget = ".claude/skills/jira-connector/SKILL.md";
    const string newTarget = ".claude/skills/linear-connector/SKILL.md";

    try
    {
      await WriteWorkspaceFileAsync(root, oldTarget);
      await NewService(Ok(EnvironmentSyncCatalog.SkillsCatalog, oldTarget))
        .RunAsync(userId, projectId, EnvironmentSyncCatalog.SkillsCatalog);

      await WriteWorkspaceFileAsync(root, newTarget);
      await NewService(Ok(EnvironmentSyncCatalog.SkillsCatalog, newTarget))
        .RunAsync(userId, projectId, EnvironmentSyncCatalog.SkillsCatalog);

      Assert.False(File.Exists(Path.Combine(root, oldTarget.Replace('/', Path.DirectorySeparatorChar))));
      Assert.True(File.Exists(Path.Combine(root, newTarget.Replace('/', Path.DirectorySeparatorChar))));
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }

  private static async Task WriteWorkspaceFileAsync(string root, string relativePath)
  {
    var absolute = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
    await File.WriteAllTextAsync(absolute, "conteudo");
  }

  /// <summary>RNF-05: um processo que estoura excecao vira Failed com o erro e NAO
  /// impede os seguintes de rodar; o estado final reflete cada um.</summary>
  [Fact]
  public async Task Run_isolates_failures_and_still_runs_remaining_processes()
  {
    var runners = EnvironmentSyncCatalog.Definitions
      .Select(d => d.Key switch
      {
        EnvironmentSyncCatalog.McpConfig =>
          new StubRunner(d.Key, _ => throw new IOException("EPERM: arquivo em uso")),
        EnvironmentSyncCatalog.SkillsCatalog =>
          new StubRunner(d.Key, _ => Task.FromResult(
            new SyncProcessOutcome(ESyncStatus.Skipped, null, Array.Empty<string>(), "nao liberado"))),
        _ => Ok(d.Key, d.Key + ".md"),
      })
      .Cast<ISyncProcessRunner>()
      .ToArray();

    var state = await NewService(runners).RunAsync(Guid.NewGuid(), Guid.NewGuid());

    Assert.Equal(nameof(ESyncStatus.Failed), state.Processes.Single(p => p.Key == EnvironmentSyncCatalog.McpConfig).Status);
    Assert.Contains("EPERM", state.Processes.Single(p => p.Key == EnvironmentSyncCatalog.McpConfig).Error);
    Assert.Equal(nameof(ESyncStatus.Skipped), state.Processes.Single(p => p.Key == EnvironmentSyncCatalog.SkillsCatalog).Status);
    Assert.Equal(nameof(ESyncStatus.Completed), state.Processes.Single(p => p.Key == EnvironmentSyncCatalog.Record).Status);
    Assert.False(state.AllCompleted);
    await _controls.Received().SaveAsync(Arg.Any<UserSyncControl>(), Arg.Any<CancellationToken>());
  }

  /// <summary>O contador assertivo da tela: o callback de progresso recebe item
  /// corrente + total do grupo durante o run.</summary>
  [Fact]
  public async Task Run_emits_per_item_progress_events()
  {
    var runners = EnvironmentSyncCatalog.Definitions
      .Select(d => d.Key == EnvironmentSyncCatalog.SkillsCatalog
        ? new StubRunner(d.Key, async ctx =>
          {
            await ctx.ReportAsync(1, 3, "skill-a/SKILL.md");
            await ctx.ReportAsync(2, 3, "skill-b/SKILL.md");
            await ctx.ReportAsync(3, 3, "skill-c/SKILL.md");
            return new SyncProcessOutcome(ESyncStatus.Completed, "h", new[] { "a", "b", "c" });
          })
        : Ok(d.Key))
      .Cast<ISyncProcessRunner>()
      .ToArray();

    var events = new List<SyncProgressEvent>();
    await NewService(runners).RunAsync(
      Guid.NewGuid(), Guid.NewGuid(), onlyKey: null,
      onProgress: ev => { events.Add(ev); return Task.CompletedTask; });

    var skillsItems = events
      .Where(e => e.ProcessKey == EnvironmentSyncCatalog.SkillsCatalog && e.CurrentItem is not null)
      .ToList();
    Assert.Equal(3, skillsItems.Count);
    Assert.All(skillsItems, e => Assert.Equal(3, e.ItemTotal));
    Assert.Equal(new[] { 1, 2, 3 }, skillsItems.Select(e => e.ItemIndex).ToArray());
    Assert.Contains(events, e => e.ProcessKey == EnvironmentSyncCatalog.SkillsCatalog && e.Status == nameof(ESyncStatus.Completed));
  }

  [Fact]
  public async Task Run_with_onlyKey_executes_a_single_process()
  {
    var executed = new List<string>();
    var runners = EnvironmentSyncCatalog.Definitions
      .Select(d => new StubRunner(d.Key, _ =>
      {
        executed.Add(d.Key);
        return Task.FromResult(new SyncProcessOutcome(ESyncStatus.Completed, null, Array.Empty<string>()));
      }))
      .Cast<ISyncProcessRunner>()
      .ToArray();

    await NewService(runners).RunAsync(Guid.NewGuid(), Guid.NewGuid(), EnvironmentSyncCatalog.McpConfig);

    var key = Assert.Single(executed);
    Assert.Equal(EnvironmentSyncCatalog.McpConfig, key);
  }
}
