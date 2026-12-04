using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Squads;
using PeopleBudget.Orchestrator.Application.Queries.Squads;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao entre o segmento de namespace
// "Squads" e o TIPO Squad (CS0118/CS0234).
using SquadAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Squad.Squad;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Squads;

// Cobre SquadHandlers (List/Get/Create/Update/Delete): filtro por projeto,
// slugify, guardas de duplicidade e not-found, activate/deactivate.
public class SquadHandlersTests
{
  private readonly ISquadRepository _repository = Substitute.For<ISquadRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  /// <summary>Default: usuario NAO restrito (escopo de squad null); o NSubstitute
  /// auto-mockaria a colecao (vazia = "restrito sem squad") e viraria o default de
  /// cabeca para baixo. Testes de escopo estreitam via <see cref="StubSquadScope"/>.</summary>
  public SquadHandlersTests()
    => _currentUser.GetSquadScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));

  private void StubSquadScope(params Guid[] squadIds)
    => _currentUser.GetSquadScopeAsync(Arg.Any<CancellationToken>())
      .Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(squadIds));

  private static SquadAggregate NewSquad(ProjectId? projectId = null)
    => SquadAggregate.Create("Squad Alpha", "squad-alpha", "desc", Guid.NewGuid(), projectId);

  private void StubFound(SquadAggregate squad)
    => _repository.GetByIdAsync(Arg.Any<SquadId>(), Arg.Any<CancellationToken>()).Returns(squad);

  private void StubMissing()
    => _repository.GetByIdAsync(Arg.Any<SquadId>(), Arg.Any<CancellationToken>()).Returns((SquadAggregate?)null);

  // ---- ListSquadsQuery ----

  [Fact]
  public async Task List_WithoutProjectFilter_ReturnsAllMapped()
  {
    _repository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SquadAggregate> { NewSquad(), NewSquad(new ProjectId(Guid.NewGuid())) });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var result = await handler.Handle(new ListSquadsQuery(), CancellationToken.None);

    Assert.Equal(2, result.Count);
  }

  [Fact]
  public async Task List_WithProjectFilter_IncludesGlobalAndMatchingOnly()
  {
    var projectId = Guid.NewGuid();
    var matching = SquadAggregate.Create("Match", "match", null, Guid.NewGuid(), new ProjectId(projectId));
    var global = SquadAggregate.Create("Global", "global", null, Guid.NewGuid(), null);
    var other = SquadAggregate.Create("Other", "other", null, Guid.NewGuid(), new ProjectId(Guid.NewGuid()));
    _repository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SquadAggregate> { matching, global, other });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.Of(new[] { projectId }));
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var result = await handler.Handle(new ListSquadsQuery(ProjectId: projectId.ToString()), CancellationToken.None);

    // Inclui a squad do projeto + a global (ProjectId null); exclui a de outro projeto.
    Assert.Equal(2, result.Count);
    Assert.Contains(result, s => s.Name == "Match");
    Assert.Contains(result, s => s.Name == "Global");
    Assert.DoesNotContain(result, s => s.Name == "Other");
  }

  /// <summary>RIC-184: perfil restrito ve SOMENTE a(s) propria(s) squad(s).</summary>
  [Fact]
  public async Task List_WhenRestricted_ReturnsOnlyOwnSquads()
  {
    var mine = NewSquad();
    var other = SquadAggregate.Create("Outra", "outra", null, Guid.NewGuid());
    _repository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SquadAggregate> { mine, other });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    StubSquadScope(mine.Id.Value);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var result = await handler.Handle(new ListSquadsQuery(), CancellationToken.None);

    var dto = Assert.Single(result);
    Assert.Equal(mine.Id.Value.ToString(), dto.Id);
  }

  /// <summary>RIC-184 (regra dura da RIC-181): restrito sem squad = lista vazia.</summary>
  [Fact]
  public async Task List_WhenRestrictedWithoutSquad_ReturnsEmpty()
  {
    _repository.ListAsync(Arg.Any<bool?>(), Arg.Any<CancellationToken>())
      .Returns(new List<SquadAggregate> { NewSquad() });
    _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
      .Returns(ProjectScope.All);
    StubSquadScope();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var result = await handler.Handle(new ListSquadsQuery(), CancellationToken.None);

    Assert.Empty(result);
  }

  /// <summary>RIC-184: squad de outra equipe e mascarada como nao-encontrada para o
  /// perfil restrito.</summary>
  [Fact]
  public async Task Get_WhenRestrictedFromAnotherSquad_ThrowsDomainException()
  {
    var squad = NewSquad();
    StubFound(squad);
    StubSquadScope(Guid.NewGuid());
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new GetSquadByIdQuery(squad.Id.Value.ToString()), CancellationToken.None));
  }

  // ---- GetSquadByIdQuery ----

  [Fact]
  public async Task Get_WhenFound_ReturnsDto()
  {
    var squad = NewSquad();
    StubFound(squad);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(new GetSquadByIdQuery(squad.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("Squad Alpha", dto.Name);
    Assert.Equal("squad-alpha", dto.Slug);
  }

  [Fact]
  public async Task Get_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetSquadByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- CreateSquadCommand ----

  [Fact]
  public async Task Create_WithExplicitSlugAndProject_UsesThem()
  {
    _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SquadAggregate?)null);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var projectId = Guid.NewGuid();
    var req = new CreateSquadRequest("Time Beta", "time-beta", "descricao");

    var dto = await handler.Handle(
      new CreateSquadCommand(req, Guid.NewGuid(), projectId.ToString()), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<SquadAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("time-beta", dto.Slug);
    Assert.Equal(projectId.ToString(), dto.ProjectId);
  }

  [Fact]
  public async Task Create_WithoutSlug_SlugifiesNameAndKeepsProjectNullWhenBlank()
  {
    _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SquadAggregate?)null);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var req = new CreateSquadRequest("My  Squad!!");

    var dto = await handler.Handle(new CreateSquadCommand(req, Guid.NewGuid()), CancellationToken.None);

    // Slugify: minusculas, nao-alfanumerico vira '-', colapsa '--' e apara '-'.
    Assert.Equal("my-squad", dto.Slug);
    Assert.Null(dto.ProjectId);
  }

  [Fact]
  public async Task Create_WithInvalidProjectId_LeavesProjectNull()
  {
    _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SquadAggregate?)null);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var req = new CreateSquadRequest("Gamma", "gamma");

    var dto = await handler.Handle(
      new CreateSquadCommand(req, Guid.NewGuid(), "nao-e-guid"), CancellationToken.None);

    Assert.Null(dto.ProjectId);
  }

  [Fact]
  public async Task Create_WhenSlugExists_ThrowsAndDoesNotPersist()
  {
    _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(NewSquad());
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var req = new CreateSquadRequest("Squad Alpha", "squad-alpha");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateSquadCommand(req, Guid.NewGuid()), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<SquadAggregate>(), Arg.Any<CancellationToken>());
  }

  // ---- Projeto da squad (formulario) ----

  private void StubExistingProject()
    => _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(ProjectAggregate.Create("PeopleBudget", "peoplebudget", "desc", Guid.NewGuid()));

  private void StubGlobalAdmin() => _currentUser.IsGlobalAdmin.Returns(true);

  private void StubProjectAdmin(Guid activeProjectId)
  {
    _currentUser.IsGlobalAdmin.Returns(false);
    _currentUser.IsProjectAdmin.Returns(true);
    _currentUser.ActiveProjectId.Returns(activeProjectId);
  }

  private void StubNoSlugClash()
    => _repository.GetBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SquadAggregate?)null);

  [Fact]
  public async Task Create_WithRequestProject_WhenGlobalAdmin_UsesRequestOverToken()
  {
    StubNoSlugClash();
    StubExistingProject();
    StubGlobalAdmin();
    var chosen = Guid.NewGuid();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, chosen.ToString()), Guid.NewGuid(), Guid.NewGuid().ToString()),
      CancellationToken.None);

    Assert.Equal(chosen.ToString(), dto.ProjectId);
  }

  [Fact]
  public async Task Create_WithEmptyRequestProject_WhenGlobalAdmin_CreatesGlobalSquad()
  {
    StubNoSlugClash();
    StubGlobalAdmin();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, ""), Guid.NewGuid(), Guid.NewGuid().ToString()),
      CancellationToken.None);

    Assert.Null(dto.ProjectId);
  }

  [Fact]
  public async Task Create_WithEmptyRequestProject_WhenProjectAdmin_ThrowsAccessDenied()
  {
    StubNoSlugClash();
    StubProjectAdmin(Guid.NewGuid());
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<ProjectAccessDeniedException>(() => handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, ""), Guid.NewGuid()),
      CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<SquadAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithOtherProject_WhenProjectAdmin_ThrowsAccessDenied()
  {
    StubNoSlugClash();
    StubExistingProject();
    StubProjectAdmin(Guid.NewGuid());
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<ProjectAccessDeniedException>(() => handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, Guid.NewGuid().ToString()), Guid.NewGuid()),
      CancellationToken.None));
  }

  [Fact]
  public async Task Create_WithActiveProject_WhenProjectAdmin_UsesIt()
  {
    StubNoSlugClash();
    StubExistingProject();
    var active = Guid.NewGuid();
    StubProjectAdmin(active);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, active.ToString()), Guid.NewGuid()),
      CancellationToken.None);

    Assert.Equal(active.ToString(), dto.ProjectId);
  }

  [Fact]
  public async Task Create_WithUnknownProject_ThrowsArgumentException()
  {
    StubNoSlugClash();
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    StubGlobalAdmin();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, Guid.NewGuid().ToString()), Guid.NewGuid()),
      CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<SquadAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Create_WithMalformedRequestProject_ThrowsArgumentException()
  {
    StubNoSlugClash();
    StubGlobalAdmin();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(
      new CreateSquadCommand(new CreateSquadRequest("Delta", "delta", null, "nao-e-guid"), Guid.NewGuid()),
      CancellationToken.None));
  }

  [Fact]
  public async Task Update_WithNewProject_WhenGlobalAdmin_AssignsIt()
  {
    var squad = NewSquad(new ProjectId(Guid.NewGuid()));
    StubFound(squad);
    StubExistingProject();
    StubGlobalAdmin();
    var target = Guid.NewGuid();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), new UpdateSquadRequest("Squad Alpha", ProjectId: target.ToString()), Guid.NewGuid()),
      CancellationToken.None);

    Assert.Equal(target.ToString(), dto.ProjectId);
    await _repository.Received(1).UpdateAsync(squad, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WithEmptyProject_WhenGlobalAdmin_MakesSquadGlobal()
  {
    var squad = NewSquad(new ProjectId(Guid.NewGuid()));
    StubFound(squad);
    StubGlobalAdmin();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), new UpdateSquadRequest("Squad Alpha", ProjectId: ""), Guid.NewGuid()),
      CancellationToken.None);

    Assert.Null(dto.ProjectId);
  }

  [Fact]
  public async Task Update_WithoutProject_KeepsCurrent()
  {
    var current = new ProjectId(Guid.NewGuid());
    var squad = NewSquad(current);
    StubFound(squad);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), new UpdateSquadRequest("Squad Alpha"), Guid.NewGuid()),
      CancellationToken.None);

    Assert.Equal(current.Value.ToString(), dto.ProjectId);
  }

  [Fact]
  public async Task Update_WithSameProject_WhenNotAdminOfIt_DoesNotCheckAccess()
  {
    var current = new ProjectId(Guid.NewGuid());
    var squad = NewSquad(current);
    StubFound(squad);
    StubProjectAdmin(Guid.NewGuid());
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    var dto = await handler.Handle(
      new UpdateSquadCommand(
        squad.Id.Value.ToString(),
        new UpdateSquadRequest("Renomeada", ProjectId: current.Value.ToString().ToUpperInvariant()),
        Guid.NewGuid()),
      CancellationToken.None);

    Assert.Equal("Renomeada", dto.Name);
    Assert.Equal(current.Value.ToString(), dto.ProjectId);
  }

  [Fact]
  public async Task Update_MovingGlobalSquad_WhenProjectAdmin_ThrowsAccessDenied()
  {
    var squad = NewSquad();
    StubFound(squad);
    StubExistingProject();
    var active = Guid.NewGuid();
    StubProjectAdmin(active);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<ProjectAccessDeniedException>(() => handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), new UpdateSquadRequest(ProjectId: active.ToString()), Guid.NewGuid()),
      CancellationToken.None));
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<SquadAggregate>(), Arg.Any<CancellationToken>());
  }

  // ---- UpdateSquadCommand ----

  [Fact]
  public async Task Update_WhenIsActiveTrue_ActivatesAndUpdates()
  {
    var squad = NewSquad();
    squad.Deactivate(Guid.NewGuid());
    StubFound(squad);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var req = new UpdateSquadRequest("Renomeada", "nova", IsActive: true);

    var dto = await handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Renomeada", dto.Name);
    Assert.True(dto.IsActive);
    await _repository.Received(1).UpdateAsync(squad, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenIsActiveFalse_Deactivates()
  {
    var squad = NewSquad();
    StubFound(squad);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);
    var req = new UpdateSquadRequest(IsActive: false);

    var dto = await handler.Handle(
      new UpdateSquadCommand(squad.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    // Nome nulo mantem o atual; IsActive=false desativa.
    Assert.Equal("Squad Alpha", dto.Name);
    Assert.False(dto.IsActive);
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new UpdateSquadCommand(Guid.NewGuid().ToString(), new UpdateSquadRequest("X"), Guid.NewGuid()),
        CancellationToken.None));
  }

  // ---- DeleteSquadCommand ----

  [Fact]
  public async Task Delete_WhenFound_DeactivatesAndUpdates()
  {
    var squad = NewSquad();
    StubFound(squad);
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await handler.Handle(
      new DeleteSquadCommand(squad.Id.Value.ToString(), Guid.NewGuid()), CancellationToken.None);

    Assert.False(squad.IsActive);
    await _repository.Received(1).UpdateAsync(squad, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Delete_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new SquadHandlers(_repository, _projects, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DeleteSquadCommand(Guid.NewGuid().ToString(), Guid.NewGuid()), CancellationToken.None));
  }
}
