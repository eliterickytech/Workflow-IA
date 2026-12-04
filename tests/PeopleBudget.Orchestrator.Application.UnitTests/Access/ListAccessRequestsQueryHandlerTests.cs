using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Queries.Access;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Access;

public class ListAccessRequestsQueryHandlerTests
{
  private readonly ICurrentUserService _current = Substitute.For<ICurrentUserService>();
  private readonly IAccessRequestRepository _requests = Substitute.For<IAccessRequestRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();

  private ListAccessRequestsQueryHandler Handler() => new(_current, _requests, _projects);

  private void ReturnsNoRequests()
    => _requests.ListAsync(Arg.Any<EAccessRequestStatus?>(),
         Arg.Any<IReadOnlyCollection<ProjectId>?>(), Arg.Any<CancellationToken>())
       .Returns(Array.Empty<AccessRequestAggregate>());

  [Fact]
  public async Task GlobalAdmin_ListsAllAreas()
  {
    _current.IsAuthenticated.Returns(true);
    _current.IsGlobalAdmin.Returns(true);
    ReturnsNoRequests();

    await Handler().Handle(new ListAccessRequestsQuery(EAccessRequestStatus.Pending), CancellationToken.None);

    await _requests.Received(1).ListAsync(EAccessRequestStatus.Pending, null, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ProjectAdmin_ListsActiveAreaOnly()
  {
    var areaId = Guid.NewGuid();
    _current.IsAuthenticated.Returns(true);
    _current.IsGlobalAdmin.Returns(false);
    _current.IsProjectAdmin.Returns(true);
    _current.ActiveProjectId.Returns(areaId);
    ReturnsNoRequests();

    await Handler().Handle(new ListAccessRequestsQuery(null), CancellationToken.None);

    await _requests.Received(1).ListAsync(
      null,
      Arg.Is<IReadOnlyCollection<ProjectId>?>(ids => ids != null && ids.Count == 1 && ids.First().Value == areaId),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NonAdmin_ReturnsEmpty_NoRepoCall()
  {
    _current.IsAuthenticated.Returns(true);
    _current.IsGlobalAdmin.Returns(false);
    _current.IsProjectAdmin.Returns(false);

    var result = await Handler().Handle(new ListAccessRequestsQuery(null), CancellationToken.None);

    Assert.Empty(result);
    await _requests.DidNotReceive().ListAsync(
      Arg.Any<EAccessRequestStatus?>(), Arg.Any<IReadOnlyCollection<ProjectId>?>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Unauthenticated_ReturnsEmpty()
  {
    _current.IsAuthenticated.Returns(false);

    var result = await Handler().Handle(new ListAccessRequestsQuery(null), CancellationToken.None);

    Assert.Empty(result);
  }
}
