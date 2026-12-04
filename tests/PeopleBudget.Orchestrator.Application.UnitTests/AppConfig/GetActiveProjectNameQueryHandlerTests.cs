using PeopleBudget.Orchestrator.Application.Queries.AppConfig;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.AppConfig;

/// <summary>Cobre a query extraida do ConfigController (RIC-99, frente 1).</summary>
public class GetActiveProjectNameQueryHandlerTests
{
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();

  [Fact]
  public async Task NullProjectId_ReturnsNullWithoutHittingRepository()
  {
    var handler = new GetActiveProjectNameQueryHandler(_projects);

    var name = await handler.Handle(new GetActiveProjectNameQuery(null), CancellationToken.None);

    Assert.Null(name);
    await _projects.DidNotReceive().GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExistingProject_ReturnsName()
  {
    var project = ProjectAggregate.Create("Orquestrador", "orq", "desc", Guid.NewGuid());
    _projects.GetByIdAsync(Arg.Any<ProjectId>(), Arg.Any<CancellationToken>()).Returns(project);
    var handler = new GetActiveProjectNameQueryHandler(_projects);

    var name = await handler.Handle(new GetActiveProjectNameQuery(Guid.NewGuid()), CancellationToken.None);

    Assert.Equal("Orquestrador", name);
  }
}
