using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Commands.Technologies;
using PeopleBudget.Orchestrator.Application.Queries.Technologies;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
// Alias de tipo pro aggregate: evita colisao entre o segmento de namespace
// "Technologies" e o TIPO Technology (CS0118/CS0234).
using TechnologyAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Technology.Technology;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Technologies;

// Cobre TechnologyHandlers (List/Get/Create/Update/Delete): happy path + DTO,
// activate/deactivate, guardas de duplicidade e not-found.
public class TechnologyHandlersTests
{
  private readonly ITechnologyRepository _repository = Substitute.For<ITechnologyRepository>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

  public TechnologyHandlersTests()
    => _currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);

  private static TechnologyAggregate NewTech()
    => TechnologyAggregate.Create("Angular", "Front", "#dd0031", "a", Guid.NewGuid());

  private void StubFound(TechnologyAggregate tech)
    => _repository.GetByIdAsync(Arg.Any<TechnologyId>(), Arg.Any<CancellationToken>()).Returns(tech);

  private void StubMissing()
    => _repository.GetByIdAsync(Arg.Any<TechnologyId>(), Arg.Any<CancellationToken>()).Returns((TechnologyAggregate?)null);

  // ---- ListTechnologiesQuery ----

  [Fact]
  public async Task List_ReturnsMappedAndForwardsIsActiveFilter()
  {
    _repository.ListAsync(false, Arg.Any<CancellationToken>())
      .Returns(new List<TechnologyAggregate> { NewTech() });
    var handler = new TechnologyHandlers(_repository, _currentUser);

    var result = await handler.Handle(new ListTechnologiesQuery(false), CancellationToken.None);

    Assert.Single(result);
    await _repository.Received(1).ListAsync(false, Arg.Any<CancellationToken>());
  }

  // ---- GetTechnologyByIdQuery ----

  [Fact]
  public async Task Get_WhenFound_ReturnsDto()
  {
    var tech = NewTech();
    StubFound(tech);
    var handler = new TechnologyHandlers(_repository, _currentUser);

    var dto = await handler.Handle(new GetTechnologyByIdQuery(tech.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal("Angular", dto.Name);
    Assert.Equal("#dd0031", dto.Color);
  }

  [Fact]
  public async Task Get_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new TechnologyHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new GetTechnologyByIdQuery(Guid.NewGuid().ToString()), CancellationToken.None));
  }

  // ---- CreateTechnologyCommand ----

  [Fact]
  public async Task Create_WhenNameFree_PersistsAndReturnsDto()
  {
    _repository.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((TechnologyAggregate?)null);
    var handler = new TechnologyHandlers(_repository, _currentUser);
    var req = new CreateTechnologyRequest("C#", "Backend", "#178600", "cs");

    var dto = await handler.Handle(new CreateTechnologyCommand(req, Guid.NewGuid()), CancellationToken.None);

    await _repository.Received(1).AddAsync(Arg.Any<TechnologyAggregate>(), Arg.Any<CancellationToken>());
    Assert.Equal("C#", dto.Name);
    Assert.Equal("Backend", dto.Description);
    Assert.Equal("#178600", dto.Color);
    Assert.Equal("cs", dto.Icon);
    Assert.True(dto.IsActive);
  }

  [Fact]
  public async Task Create_WhenNameExists_ThrowsAndDoesNotPersist()
  {
    _repository.GetByNameAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(NewTech());
    var handler = new TechnologyHandlers(_repository, _currentUser);
    var req = new CreateTechnologyRequest("Angular");

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new CreateTechnologyCommand(req, Guid.NewGuid()), CancellationToken.None));
    await _repository.DidNotReceive().AddAsync(Arg.Any<TechnologyAggregate>(), Arg.Any<CancellationToken>());
  }

  // ---- UpdateTechnologyCommand ----

  [Fact]
  public async Task Update_WhenIsActiveTrue_ActivatesAndUpdates()
  {
    var tech = NewTech();
    tech.Deactivate(Guid.NewGuid());
    StubFound(tech);
    var handler = new TechnologyHandlers(_repository, _currentUser);
    var req = new UpdateTechnologyRequest("Vue", "novo", "#42b883", "v", IsActive: true);

    var dto = await handler.Handle(
      new UpdateTechnologyCommand(tech.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Vue", dto.Name);
    Assert.True(dto.IsActive);
    await _repository.Received(1).UpdateAsync(tech, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Update_WhenIsActiveFalse_Deactivates()
  {
    var tech = NewTech();
    StubFound(tech);
    var handler = new TechnologyHandlers(_repository, _currentUser);
    var req = new UpdateTechnologyRequest(IsActive: false);

    var dto = await handler.Handle(
      new UpdateTechnologyCommand(tech.Id.Value.ToString(), req, Guid.NewGuid()), CancellationToken.None);

    // Nome nulo mantem o atual; IsActive=false desativa.
    Assert.Equal("Angular", dto.Name);
    Assert.False(dto.IsActive);
  }

  [Fact]
  public async Task Update_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new TechnologyHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(
        new UpdateTechnologyCommand(Guid.NewGuid().ToString(), new UpdateTechnologyRequest("X"), Guid.NewGuid()),
        CancellationToken.None));
  }

  // ---- DeleteTechnologyCommand ----

  [Fact]
  public async Task Delete_WhenFound_DeactivatesAndUpdates()
  {
    var tech = NewTech();
    StubFound(tech);
    var handler = new TechnologyHandlers(_repository, _currentUser);

    await handler.Handle(
      new DeleteTechnologyCommand(tech.Id.Value.ToString(), Guid.NewGuid()), CancellationToken.None);

    Assert.False(tech.IsActive);
    await _repository.Received(1).UpdateAsync(tech, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Delete_WhenMissing_ThrowsDomainException()
  {
    StubMissing();
    var handler = new TechnologyHandlers(_repository, _currentUser);

    await Assert.ThrowsAsync<DomainException>(
      () => handler.Handle(new DeleteTechnologyCommand(Guid.NewGuid().ToString(), Guid.NewGuid()), CancellationToken.None));
  }
}
