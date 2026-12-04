using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// Teste de integracao (mongod real via MongoFixture) do MongoAccessRequestRepository
/// na colecao "access_requests". Valida o round-trip do ClassMap (UserId nullable com
/// SetIgnoreIfNull, DecidedBy via NullableSerializer&lt;Guid&gt;, enum como string) e os
/// filtros de ListAsync / GetPendingByEmailAndArea.
/// </summary>
[Collection("mongo")]
public class MongoAccessRequestRepositoryTests
{
  private readonly MongoAccessRequestRepository _repository;

  public MongoAccessRequestRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<AccessRequestAggregate>("access_requests");
    _repository = new MongoAccessRequestRepository(fixture.Database);
  }

  private static AccessRequestAggregate New(
    ProjectId? area = null, string email = "user@totvs.com.br", UserId? userId = null, string? just = null)
    => AccessRequestAggregate.Create(area ?? ProjectId.CreateNew(), email, "User Name", userId, just);

  [Fact]
  public async Task AddThenGetById_RoundTrips_AllFields()
  {
    var area = ProjectId.CreateNew();
    var ar = New(area, "novo@totvs.com.br", just: "preciso de acesso");
    await _repository.AddAsync(ar);

    var found = await _repository.GetByIdAsync(ar.Id);

    Assert.NotNull(found);
    Assert.Equal(ar.Id, found!.Id);
    Assert.Equal("novo@totvs.com.br", found.Email);
    Assert.Equal("User Name", found.DisplayName);
    Assert.Equal(area, found.AreaId);
    Assert.Equal("preciso de acesso", found.Justification);
    Assert.Equal(EAccessRequestStatus.Pending, found.Status);
    Assert.Null(found.UserId);
    Assert.Null(found.DecidedBy);
  }

  [Fact]
  public async Task AddWithUserId_RoundTrips()
  {
    var userId = UserId.CreateNew();
    var ar = New(userId: userId);
    await _repository.AddAsync(ar);

    var found = await _repository.GetByIdAsync(ar.Id);

    Assert.Equal(userId, found!.UserId);
  }

  [Fact]
  public async Task Approve_ThenUpdate_PersistsDecisionAudit()
  {
    var ar = New();
    await _repository.AddAsync(ar);
    var decidedBy = Guid.NewGuid();
    ar.Approve(decidedBy);
    await _repository.UpdateAsync(ar);

    var found = await _repository.GetByIdAsync(ar.Id);

    Assert.Equal(EAccessRequestStatus.Approved, found!.Status);
    Assert.Equal(decidedBy, found.DecidedBy);
    Assert.NotNull(found.DecidedAt);
  }

  [Fact]
  public async Task GetPendingByEmailAndArea_MatchesPending_NotOtherArea()
  {
    var area = ProjectId.CreateNew();
    await _repository.AddAsync(New(area, "ric@totvs.com.br"));

    Assert.NotNull(await _repository.GetPendingByEmailAndAreaAsync("ric@totvs.com.br", area));
    Assert.Null(await _repository.GetPendingByEmailAndAreaAsync("ric@totvs.com.br", ProjectId.CreateNew()));
  }

  [Fact]
  public async Task ListAsync_FiltersByStatusAndAreas()
  {
    var areaA = ProjectId.CreateNew();
    var areaB = ProjectId.CreateNew();
    await _repository.AddAsync(New(areaA, "a@t.com"));
    await _repository.AddAsync(New(areaB, "b@t.com"));

    var onlyA = await _repository.ListAsync(EAccessRequestStatus.Pending, new[] { areaA });
    Assert.Single(onlyA);
    Assert.Equal(areaA, onlyA[0].AreaId);

    var all = await _repository.ListAsync(EAccessRequestStatus.Pending, null);
    Assert.Equal(2, all.Count);

    var none = await _repository.ListAsync(EAccessRequestStatus.Pending, Array.Empty<ProjectId>());
    Assert.Empty(none);
  }
}
