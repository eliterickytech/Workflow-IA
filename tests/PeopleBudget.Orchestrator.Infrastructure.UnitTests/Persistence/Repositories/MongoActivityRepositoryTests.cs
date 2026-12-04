using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ActivityAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Activity.Activity;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO (mongod real via MongoFixture) do MongoActivityRepository.
// Colecao "activities". Cobre round-trip, filtros de ListAsync, contagens e
// consultas auxiliares (GetRecent/GetCompletedSince).
[Collection("mongo")]
public class MongoActivityRepositoryTests
{
  private readonly MongoActivityRepository _repository;

  public MongoActivityRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<ActivityAggregate>("activities");
    _repository = new MongoActivityRepository(fixture.Database);
  }

  private static ActivityAggregate NewActivity(
    string code = "DRH-1",
    string title = "Titulo",
    Guid? projectId = null,
    IEnumerable<Guid>? subProjectIds = null,
    Guid? createdBy = null,
    decimal estimate = 3m)
    => ActivityAggregate.Create(
      code,
      title,
      "descricao",
      "S1",
      WorkflowId.CreateNew(),
      projectId ?? Guid.NewGuid(),
      subProjectIds,
      createdBy ?? Guid.NewGuid(),
      estimate);

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var sub = Guid.NewGuid();
    var project = Guid.NewGuid();
    var activity = NewActivity(projectId: project, subProjectIds: new[] { sub });

    await _repository.AddAsync(activity);
    var found = await _repository.GetByIdAsync(activity.Id);

    Assert.NotNull(found);
    Assert.Equal(activity.Id, found!.Id);
    Assert.Equal("DRH-1", found.Code);
    Assert.Equal("Titulo", found.Title);
    Assert.Equal(project, found.ProjectId);
    Assert.Equal(3m, found.Estimate);
    Assert.Contains(sub, found.SubProjectIds);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(ActivityId.CreateNew()));
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var activity = NewActivity();
    await _repository.AddAsync(activity);

    activity.UpdateInfo("Novo titulo", "nova desc", "S2", 8m, Guid.NewGuid());
    await _repository.UpdateAsync(activity);

    var found = await _repository.GetByIdAsync(activity.Id);
    Assert.Equal("Novo titulo", found!.Title);
    Assert.Equal(8m, found.Estimate);
  }

  [Fact]
  public async Task DeleteAsync_RemovesAndReturnsTrue()
  {
    var activity = NewActivity();
    await _repository.AddAsync(activity);

    var deleted = await _repository.DeleteAsync(activity.Id);

    Assert.True(deleted);
    Assert.Null(await _repository.GetByIdAsync(activity.Id));
  }

  [Fact]
  public async Task DeleteAsync_WhenMissing_ReturnsFalse()
  {
    Assert.False(await _repository.DeleteAsync(ActivityId.CreateNew()));
  }

  [Fact]
  public async Task ListAsync_FiltersBySearch()
  {
    await _repository.AddAsync(NewActivity(code: "AAA-1", title: "Alpha"));
    await _repository.AddAsync(NewActivity(code: "BBB-2", title: "Beta"));

    var (items, total) = await _repository.ListAsync(
      status: null, search: "Alpha", createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(1, total);
    Assert.Equal("AAA-1", items[0].Code);
  }

  [Fact]
  public async Task ListAsync_FiltersByCreatedBy()
  {
    var owner = Guid.NewGuid();
    await _repository.AddAsync(NewActivity(createdBy: owner));
    await _repository.AddAsync(NewActivity(createdBy: Guid.NewGuid()));

    var (items, total) = await _repository.ListAsync(
      status: null, search: null, createdBy: owner.ToString(), projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(1, total);
    Assert.All(items, a => Assert.Equal(owner, a.CreatedBy));
  }

  [Fact]
  public async Task ListAsync_FiltersByProjectId()
  {
    var project = Guid.NewGuid();
    await _repository.AddAsync(NewActivity(projectId: project));
    await _repository.AddAsync(NewActivity(projectId: Guid.NewGuid()));

    var (items, total) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: project.ToString(), subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(1, total);
    Assert.All(items, a => Assert.Equal(project, a.ProjectId));
  }

  [Fact]
  public async Task ListAsync_ScopesByAllowedProjectIds()
  {
    var projectA = Guid.NewGuid();
    var projectB = Guid.NewGuid();
    await _repository.AddAsync(NewActivity(projectId: projectA));
    await _repository.AddAsync(NewActivity(projectId: projectB));

    // allowedProjectIds restringe ao conjunto (RIC-87). So o projeto A aparece.
    var (scoped, scopedTotal) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: new[] { projectA }, allowedSquadIds: null);
    Assert.Equal(1, scopedTotal);
    Assert.All(scoped, a => Assert.Equal(projectA, a.ProjectId));

    // Conjunto vazio => $in [] => nada visivel (usuario sem projeto acessivel).
    var (none, noneTotal) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: Array.Empty<Guid>(), allowedSquadIds: null);
    Assert.Equal(0, noneTotal);
    Assert.Empty(none);
  }

  /// <summary>Escopo por squad (RIC-181): so atividades da(s) squad(s) permitidas
  /// aparecem; atividade SEM squad nao casa o $in; conjunto vazio = nada visivel
  /// (regra dura: usuario sem squad nao ve nada).</summary>
  [Fact]
  public async Task ListAsync_ScopesByAllowedSquadIds()
  {
    var squadA = Guid.NewGuid();
    var squadB = Guid.NewGuid();
    var actor = Guid.NewGuid();

    var inSquadA = NewActivity(code: "SQ-A");
    inSquadA.AssignOwnership(actor, squadA, actor);
    await _repository.AddAsync(inSquadA);

    var inSquadB = NewActivity(code: "SQ-B");
    inSquadB.AssignOwnership(actor, squadB, actor);
    await _repository.AddAsync(inSquadB);

    await _repository.AddAsync(NewActivity(code: "SEM-SQUAD"));

    var (scoped, scopedTotal) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: new[] { squadA });
    Assert.Equal(1, scopedTotal);
    Assert.Equal("SQ-A", scoped[0].Code);

    var (none, noneTotal) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: Array.Empty<Guid>());
    Assert.Equal(0, noneTotal);
    Assert.Empty(none);
  }

  [Fact]
  public async Task ListAsync_FiltersBySubProjectId_UnmatchedReturnsEmpty()
  {
    await _repository.AddAsync(NewActivity(subProjectIds: new[] { Guid.NewGuid() }));

    // subProjectIds e persistido como array de subdocs {_id, subProjectId}; passar
    // um guid inexistente exercita o ramo do filtro e retorna vazio.
    var (_, total) = await _repository.ListAsync(
      status: null, search: null, createdBy: null, projectId: null, subProjectId: Guid.NewGuid().ToString(),
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(0, total);
  }

  [Fact]
  public async Task ListAsync_FiltersByStatus_Completed()
  {
    var completed = NewActivity(code: "C-1");
    completed.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Completed, DateTime.UtcNow, DateTime.UtcNow, Guid.NewGuid());
    await _repository.AddAsync(completed);
    await _repository.AddAsync(NewActivity(code: "P-1"));

    var (items, total) = await _repository.ListAsync(
      status: "Completed", search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 1, pageSize: 20, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(1, total);
    Assert.Equal("C-1", items[0].Code);
  }

  [Fact]
  public async Task ListAsync_UnknownStatus_IsIgnored()
  {
    await _repository.AddAsync(NewActivity());

    var (_, total) = await _repository.ListAsync(
      status: "Bogus", search: null, createdBy: null, projectId: null, subProjectId: null,
      page: 0, pageSize: 200, allowedProjectIds: null, allowedSquadIds: null);

    Assert.Equal(1, total);
  }

  [Fact]
  public async Task GetStatusCountsAsync_ReturnsBucketedCounts()
  {
    // Pendente = ativa sem execucao (statusId null) OU status Pending.
    await _repository.AddAsync(NewActivity(code: "N-1"));

    var pending = NewActivity(code: "P-1");
    pending.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Pending, DateTime.UtcNow, null, null);
    await _repository.AddAsync(pending);

    var running = NewActivity(code: "R-1");
    running.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Running, DateTime.UtcNow, null, null);
    await _repository.AddAsync(running);

    var completed = NewActivity(code: "C-1");
    completed.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Completed, DateTime.UtcNow, DateTime.UtcNow, null);
    await _repository.AddAsync(completed);

    var failed = NewActivity(code: "F-1");
    failed.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Failed, DateTime.UtcNow, DateTime.UtcNow, null);
    await _repository.AddAsync(failed);

    var inactive = NewActivity(code: "I-1");
    inactive.Deactivate(Guid.NewGuid());
    await _repository.AddAsync(inactive);

    var counts = await _repository.GetStatusCountsAsync(null, null, null, null, null, null);

    Assert.Equal(6, counts.Total);
    Assert.Equal(2, counts.Pending);
    Assert.Equal(1, counts.Running);
    Assert.Equal(1, counts.Completed);
    Assert.Equal(1, counts.Failed);
    Assert.Equal(1, counts.Inactive);
  }

  [Fact]
  public async Task GetRecentAsync_ReturnsMostRecentFirst()
  {
    await _repository.AddAsync(NewActivity(code: "OLD"));
    await Task.Delay(15);
    await _repository.AddAsync(NewActivity(code: "NEW"));

    var recent = await _repository.GetRecentAsync(1);

    Assert.Single(recent);
    Assert.Equal("NEW", recent[0].Code);
  }

  [Fact]
  public async Task GetCompletedSinceAsync_ReturnsCompletedAfterThreshold()
  {
    var since = DateTime.UtcNow.AddMinutes(-5);

    var completed = NewActivity(code: "C-1");
    completed.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Completed, DateTime.UtcNow, DateTime.UtcNow, null);
    await _repository.AddAsync(completed);

    var running = NewActivity(code: "R-1");
    running.RegisterExecution(Guid.NewGuid(), EExecutionStatus.Running, DateTime.UtcNow, null, null);
    await _repository.AddAsync(running);

    var result = await _repository.GetCompletedSinceAsync(since);

    Assert.Single(result);
    Assert.Equal("C-1", result[0].Code);
  }
}
