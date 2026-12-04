using PeopleBudget.Orchestrator.TestCommon;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Materialization;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using MemoryAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Memory.Memory;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-179: a projecao por atividade E um run OnActivity do motor (adapters
/// agents/instructions/guardrails), com historico em catalog_sync_runs e status
/// cacheado do hub INTOCADO. Sem Activity a projecao segue recusada; a limpeza
/// exige os 3 gates; re-projetar apos limpar re-hidrata identico do banco.
/// </summary>
[Collection("mongo")]
public sealed class ActivityProjectionIntegrationTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  private readonly MongoFixture _fx;
  private readonly MongoActivityRepository _activities;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly MongoCatalogSyncStore _store;

  public ActivityProjectionIntegrationTests(MongoFixture fx)
  {
    _fx = fx;
    foreach (var c in new[]
    {
      "projects", "memories", "activities", "workflows", "agents", "skills",
      "catalog_families", "catalog_sync_state", "catalog_sync_runs"
    })
      fx.Database.DropCollection(c);
    _activities = new MongoActivityRepository(fx.Database);
    _families = new MongoCatalogFamilyRepository(fx.Database);
    _store = new MongoCatalogSyncStore(fx.Database);
  }

  private CatalogSyncService BuildSync()
  {
    var agents = new MongoAgentRepository(_fx.Database, new NoOpDomainEventDispatcher());
    var families = new ICatalogSyncFamily[]
    {
      new AgentsActivityCatalogSyncFamily(
        new MongoProjectRepository(_fx.Database),
        agents,
        new MongoSkillRepository(_fx.Database)),
      new InstructionsActivityCatalogSyncFamily(agents),
      new GuardrailsActivityCatalogSyncFamily(agents)
    };
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = null }));
    return new CatalogSyncService(resolver, new CanonicalContentHasher(), _store, _families,
      families, NullLogger<CatalogSyncService>.Instance);
  }

  private ProjectActivitySubsetCommandHandler NewProjectHandler()
    => new(_activities, BuildSync(), Options.Create(new MaterializationOptions { Enabled = true }));

  private async Task SeedOnActivityFamiliesAsync()
  {
    foreach (var name in new[] { "agents", "instructions", "guardrails" })
      await _families.AddAsync(CatalogFamily.Create(
        name, name, ESyncDirection.DbToFile, ESyncTrigger.OnActivity, Actor));
  }

  private sealed class NoopRagQueue : IRagIndexingQueue
  {
    public ValueTask EnqueueAsync(RagIndexingJob job, CancellationToken ct = default) => ValueTask.CompletedTask;
  }

  [Fact]
  public async Task Projection_ViaMotor_Lifecycle_Clean_Rehydrate_EndToEnd()
  {
    await SeedOnActivityFamiliesAsync();

    var project = ProjectAggregate.Create("HR PeopleBudget", "hr-peoplebudget", "d", Actor);
    project.AddSubProject("hr-peoplebudget-ui", null, "d", null, "../hr-peoplebudget/hr-peoplebudget-ui", Actor);
    var subProjectId = project.SubProjects.First().Id.Value;
    await _fx.Database.GetCollection<ProjectAggregate>("projects").InsertOneAsync(project);

    var memory = MemoryAggregate.Create("regra-x", "conteudo da memoria", EMemoryType.Project);
    memory.SetProvenance(new CatalogProvenance("data/hr-peoplebudget/memory/regra-x.md", "hash", DateTime.UtcNow, ECatalogOrigin.File));
    await _fx.Database.GetCollection<MemoryAggregate>("memories").InsertOneAsync(memory);

    var activity = ActivityAggregate.Create(
      "RIC-179", "t", "d", "s", WorkflowId.CreateNew(), project.Id.Value, new[] { subProjectId }, Actor, 3m);
    await _activities.AddAsync(activity);

    var root = Path.Combine(Path.GetTempPath(), "ric179-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);

    try
    {
      var projected = await NewProjectHandler().Handle(new ProjectActivitySubsetCommand(
        project.Id.Value, subProjectId, root, "RIC-179", Array.Empty<Guid>(), Actor), CancellationToken.None);

      Assert.Equal(root, projected.MaterializedPath);
      var memoryFile = Path.Combine(root, "data", "hr-peoplebudget", "memory", "regra-x.md");
      Assert.False(File.Exists(memoryFile));
      Assert.False(File.Exists(Path.Combine(root, ".ai", "hr-peoplebudget", "config.json")));

      var run = Assert.Single(await _store.RecentRunsAsync(1));
      Assert.NotNull(run.FinishedAt);
      Assert.DoesNotContain(run.Items, i => i.ItemKey == "data/hr-peoplebudget/memory/regra-x.md");

      var hubState = await _store.GetStateAsync(new CatalogSyncScope(Actor, project.Id.Value));
      Assert.Empty(hubState.Families);

      var cleanHandler = new CleanActivityProjectionCommandHandler(_activities, new ActivityWorkspaceCleaner());
      var blocked = await Assert.ThrowsAsync<InvalidOperationException>(
        () => cleanHandler.Handle(new CleanActivityProjectionCommand(subProjectId, "RIC-179", Actor), CancellationToken.None));
      Assert.Contains("gates faltantes", blocked.Message);

      var gateHandler = new TransitionActivityGateCommandHandler(_activities, new NoopRagQueue());
      await gateHandler.Handle(new TransitionActivityGateCommand("RIC-179", EActivityGate.CodeInPr, Actor), CancellationToken.None);
      await gateHandler.Handle(new TransitionActivityGateCommand("RIC-179", EActivityGate.ArtifactsSynced, Actor), CancellationToken.None);
      await gateHandler.Handle(new TransitionActivityGateCommand("RIC-179", EActivityGate.RagIndexed, Actor), CancellationToken.None);

      var cleaned = await cleanHandler.Handle(
        new CleanActivityProjectionCommand(subProjectId, "RIC-179", Actor), CancellationToken.None);
      Assert.NotNull(cleaned.CleanedAt);
      Assert.False(Directory.Exists(Path.Combine(root, "data")));

      var rehydrated = await NewProjectHandler().Handle(new ProjectActivitySubsetCommand(
        project.Id.Value, subProjectId, root, "RIC-179", Array.Empty<Guid>(), Actor), CancellationToken.None);
      Assert.Null(rehydrated.CleanedAt);
      Assert.False(File.Exists(memoryFile));
    }
    finally
    {
      if (Directory.Exists(root))
        Directory.Delete(root, true);
    }
  }

  [Fact]
  public async Task Projection_WithoutActivity_IsRefused()
  {
    await SeedOnActivityFamiliesAsync();

    var ex = await Assert.ThrowsAsync<InvalidOperationException>(
      () => NewProjectHandler().Handle(new ProjectActivitySubsetCommand(
        Guid.NewGuid(), Guid.NewGuid(), Path.GetTempPath(), "SEM-ATIVIDADE", Array.Empty<Guid>(), Actor), CancellationToken.None));

    Assert.Contains("Cadastre a atividade", ex.Message);
  }

  [Fact]
  public async Task ActivityRun_DoesNotReadOrOverwriteExistingMemory()
  {
    await SeedOnActivityFamiliesAsync();

    var project = ProjectAggregate.Create("HR PeopleBudget", "hr-peoplebudget", "d", Actor);
    await _fx.Database.GetCollection<ProjectAggregate>("projects").InsertOneAsync(project);
    var memory = MemoryAggregate.Create("regra-x", "conteudo canonico", EMemoryType.Project);
    memory.SetProvenance(new CatalogProvenance("data/memory/regra-x.md", "hash", DateTime.UtcNow, ECatalogOrigin.File));
    await _fx.Database.GetCollection<MemoryAggregate>("memories").InsertOneAsync(memory);

    var root = Path.Combine(Path.GetTempPath(), "ric179b-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(root, "data", "memory"));
    File.WriteAllText(Path.Combine(root, "data", "memory", "regra-x.md"), "editado no cwd");

    try
    {
      var context = new CatalogSyncActivityContext(root, "RIC-179", Array.Empty<Guid>());
      var result = await BuildSync().RunAsync(
        ECatalogSyncMode.Apply, Actor, new CatalogSyncScope(Actor, project.Id.Value), null, context);

      Assert.DoesNotContain(result.Items, i => i.Key == "data/memory/regra-x.md");
      Assert.Equal("editado no cwd", File.ReadAllText(Path.Combine(root, "data", "memory", "regra-x.md")));
    }
    finally
    {
      Directory.Delete(root, true);
    }
  }
}
