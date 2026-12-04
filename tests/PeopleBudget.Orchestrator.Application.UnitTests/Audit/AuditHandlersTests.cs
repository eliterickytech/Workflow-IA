using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Audit;

// Cobre a query paginada de audit logs: repassa filtros ao repositorio, mapeia
// os itens e monta o PagedResult com os metadados de paginacao.
public class AuditHandlersTests
{
  [Fact]
  public async Task List_MapsItemsAndBuildsPagedResult()
  {
    var repo = Substitute.For<IAuditLogRepository>();
    var currentUser = Substitute.For<ICurrentUserService>();
    currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    var log = AuditLog.Create(
      "user_updated", "actor-1", "actor@x.com",
      "target-1", "target@x.com",
      new Dictionary<string, string> { ["field"] = "name" }, "10.0.0.1", "agent");
    repo.ListAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<int>(), Arg.Any<int>(),
        Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>(), Arg.Any<string?>())
      .Returns(((IReadOnlyList<AuditLog>)new List<AuditLog> { log }, 1));
    var handler = new ListAuditLogsQueryHandler(repo, currentUser);
    var query = new ListAuditLogsQuery(Action: "user_updated", Page: 2, PageSize: 10);

    var res = await handler.Handle(query, CancellationToken.None);

    var dto = Assert.Single(res.Items);
    Assert.Equal("user_updated", dto.Action);
    Assert.Equal("actor-1", dto.ActorUserId);
    Assert.Equal("target-1", dto.TargetUserId);
    Assert.Equal(1, res.Total);
    Assert.Equal(2, res.Page);
    Assert.Equal(10, res.PageSize);
    await repo.Received(1).ListAsync(
      "user_updated", null, null, null, null, 2, 10, null, Arg.Any<CancellationToken>(), null);
  }

  [Fact]
  public async Task Summary_MapsCountsFromRepository()
  {
    var repo = Substitute.For<IAuditLogRepository>();
    var currentUser = Substitute.For<ICurrentUserService>();
    currentUser.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    repo.SummaryAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
        Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<IReadOnlyCollection<Guid>?>(),
        Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
      .Returns(new AuditSummaryCounts(Today: 4, Failures: 2, Denied: 1, Sensitive: 3, Total: 9));
    var handler = new GetAuditSummaryQueryHandler(repo, currentUser);

    var res = await handler.Handle(new GetAuditSummaryQuery(), CancellationToken.None);

    Assert.Equal(4, res.Today);
    Assert.Equal(2, res.Failures);
    Assert.Equal(1, res.Denied);
    Assert.Equal(3, res.Sensitive);
    Assert.Equal(9, res.Total);
    await repo.Received(1).SummaryAsync(
      null, null, null, null, null, null, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
  }
}
