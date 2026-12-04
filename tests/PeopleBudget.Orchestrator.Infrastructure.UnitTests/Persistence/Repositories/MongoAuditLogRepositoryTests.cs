using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoAuditLogRepository. Colecao "audit_logs".
[Collection("mongo")]
public class MongoAuditLogRepositoryTests
{
  private readonly MongoAuditLogRepository _repository;

  public MongoAuditLogRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<AuditLog>("audit_logs");
    _repository = new MongoAuditLogRepository(fixture.Database);
  }

  private static AuditLog NewLog(
    string action = AuditAction.LoginSuccess,
    string actorUserId = "actor-1",
    string actorEmail = "actor@test.com",
    string? targetUserId = null,
    string? targetEmail = null)
    => AuditLog.Create(action, actorUserId, actorEmail, targetUserId, targetEmail);

  [Fact]
  public async Task AddAsync_ThenList_RoundTrips()
  {
    var log = NewLog(targetEmail: "victim@test.com");

    await _repository.AddAsync(log);
    var (items, total) = await _repository.ListAsync(null, null, null, null, null, 1, 20);

    Assert.Equal(1, total);
    Assert.Equal(log.Id, items[0].Id);
    Assert.Equal(AuditAction.LoginSuccess, items[0].Action);
    Assert.Equal("victim@test.com", items[0].TargetEmail);
  }

  [Fact]
  public async Task ListAsync_FiltersByActionActorAndTarget()
  {
    await _repository.AddAsync(NewLog(action: AuditAction.LoginSuccess, actorUserId: "a1", targetUserId: "t1"));
    await _repository.AddAsync(NewLog(action: AuditAction.LoginFailed, actorUserId: "a2", targetUserId: "t2"));

    var (byAction, _) = await _repository.ListAsync(AuditAction.LoginFailed, null, null, null, null, 1, 20);
    Assert.Single(byAction);
    Assert.Equal("a2", byAction[0].ActorUserId);

    var (byActor, _) = await _repository.ListAsync(null, "a1", null, null, null, 1, 20);
    Assert.Single(byActor);

    var (byTarget, _) = await _repository.ListAsync(null, null, "t2", null, null, 1, 20);
    Assert.Single(byTarget);
  }

  [Fact]
  public async Task ListAsync_FiltersByDateRangeAndPaginates()
  {
    await _repository.AddAsync(NewLog());
    await _repository.AddAsync(NewLog());

    var from = DateTime.UtcNow.AddDays(-1);
    var to = DateTime.UtcNow.AddDays(1);

    var (items, total) = await _repository.ListAsync(null, null, null, from, to, page: 0, pageSize: 1);

    Assert.Equal(2, total);
    Assert.Single(items); // pageSize=1 limita a pagina
  }

  [Fact]
  public async Task CountByActionAndTargetEmailAsync_CountsMatches()
  {
    var since = DateTime.UtcNow.AddMinutes(-5);
    await _repository.AddAsync(NewLog(action: AuditAction.PasswordPolicyViolation, targetEmail: "u@test.com"));
    await _repository.AddAsync(NewLog(action: AuditAction.PasswordPolicyViolation, targetEmail: "u@test.com"));
    await _repository.AddAsync(NewLog(action: AuditAction.PasswordPolicyViolation, targetEmail: "other@test.com"));

    var count = await _repository.CountByActionAndTargetEmailAsync(
      AuditAction.PasswordPolicyViolation, "U@Test.com", since);

    Assert.Equal(2, count);
  }

  [Fact]
  public async Task CountByActionAndTargetEmailAsync_WhenBlank_ReturnsZero()
  {
    Assert.Equal(0, await _repository.CountByActionAndTargetEmailAsync("", "u@test.com", DateTime.UtcNow));
  }

  [Fact]
  public async Task GetLatestByActionAndTargetEmailAsync_ReturnsMostRecent()
  {
    await _repository.AddAsync(NewLog(action: AuditAction.LoginFailed, actorUserId: "first", targetEmail: "u@test.com"));
    await Task.Delay(20);
    await _repository.AddAsync(NewLog(action: AuditAction.LoginFailed, actorUserId: "second", targetEmail: "u@test.com"));

    var latest = await _repository.GetLatestByActionAndTargetEmailAsync(AuditAction.LoginFailed, "u@test.com");

    Assert.NotNull(latest);
    Assert.Equal("second", latest!.ActorUserId);
  }

  [Fact]
  public async Task GetLatestByActionAndTargetEmailAsync_WhenBlankOrMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetLatestByActionAndTargetEmailAsync("", "u@test.com"));
    Assert.Null(await _repository.GetLatestByActionAndTargetEmailAsync(AuditAction.LoginFailed, "none@test.com"));
  }

  [Fact]
  public async Task SummaryAsync_CountsByResultAndCategory()
  {
    await _repository.AddAsync(AuditLog.Create(
      "user_updated", "a", "a@x.com", category: AuditCategory.Crud, result: AuditResult.Success));
    await _repository.AddAsync(AuditLog.Create(
      "login_failed", "a", "a@x.com", category: AuditCategory.Auth, result: AuditResult.Failure));
    await _repository.AddAsync(AuditLog.Create(
      "workflow_deleted", "a", "a@x.com", category: AuditCategory.Crud, result: AuditResult.Denied));
    await _repository.AddAsync(AuditLog.Create(
      "password_changed", "a", "a@x.com", category: AuditCategory.Security, result: AuditResult.Success));

    var counts = await _repository.SummaryAsync(
      null, null, null, null, null, null, DateTime.UtcNow.AddDays(-1));

    Assert.Equal(4, counts.Total);
    Assert.Equal(4, counts.Today);
    Assert.Equal(1, counts.Failures);
    Assert.Equal(1, counts.Denied);
    Assert.Equal(1, counts.Sensitive);
  }

  [Fact]
  public async Task SetHttpResponseAsync_EnrichesResponseAndResult()
  {
    var log = AuditLog.Create(
      "user_updated", "a", "a@x.com",
      channel: AuditChannel.Http, category: AuditCategory.Crud, result: AuditResult.Success,
      request: "{\"name\":\"ana\"}");
    await _repository.AddAsync(log);

    await _repository.SetHttpResponseAsync(log.Id.Value.ToString(), "{\"ok\":true}", null, 200);

    var (items, _) = await _repository.ListAsync(null, null, null, null, null, 1, 20);
    var saved = Assert.Single(items);
    Assert.Equal("{\"ok\":true}", saved.Response);
    Assert.Equal(AuditResult.Success, saved.Result);
  }

  [Fact]
  public async Task SetHttpResponseAsync_WhenDenied_SetsErrorAndDeniedResult()
  {
    var log = AuditLog.Create(
      "user_updated", "a", "a@x.com",
      channel: AuditChannel.Http, category: AuditCategory.Crud, result: AuditResult.Success);
    await _repository.AddAsync(log);

    await _repository.SetHttpResponseAsync(log.Id.Value.ToString(), "forbidden", "forbidden", 403);

    var (items, _) = await _repository.ListAsync(null, null, null, null, null, 1, 20);
    var saved = Assert.Single(items);
    Assert.Equal(AuditResult.Denied, saved.Result);
    Assert.Equal("forbidden", saved.Error);
  }
}
