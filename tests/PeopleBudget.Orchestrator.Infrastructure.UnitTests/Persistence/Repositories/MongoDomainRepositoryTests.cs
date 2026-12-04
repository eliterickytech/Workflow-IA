using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using DomainAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoDomainRepository. Colecao "domains".
[Collection("mongo")]
public class MongoDomainRepositoryTests
{
  private readonly MongoDomainRepository _repository;

  public MongoDomainRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<DomainAggregate>("domains");
    _repository = new MongoDomainRepository(fixture.Database);
  }

  private static DomainAggregate NewDomain(ProjectId? projectId = null)
    => DomainAggregate.Create(projectId ?? ProjectId.CreateNew(), Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var project = ProjectId.CreateNew();
    var domain = NewDomain(project);
    domain.AddUrl("https://Example.com/");

    await _repository.AddAsync(domain);
    var found = await _repository.GetByIdAsync(domain.Id);

    Assert.NotNull(found);
    Assert.Equal(domain.Id, found!.Id);
    Assert.Equal(project, found.ProjectId);
    Assert.Single(found.Urls);
    Assert.Equal("https://example.com", found.Urls.First().Url);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(DomainId.CreateNew()));
  }

  [Fact]
  public async Task GetByProjectIdAsync_ReturnsMatch()
  {
    var project = ProjectId.CreateNew();
    await _repository.AddAsync(NewDomain(project));
    await _repository.AddAsync(NewDomain());

    var found = await _repository.GetByProjectIdAsync(project);

    Assert.NotNull(found);
    Assert.Equal(project, found!.ProjectId);
  }

  [Fact]
  public async Task GetByProjectIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByProjectIdAsync(ProjectId.CreateNew()));
  }

  [Fact]
  public async Task ResolveByUrlAsync_FindsActiveUrlNormalized()
  {
    var domain = NewDomain();
    domain.AddUrl("https://portal.test.com");
    await _repository.AddAsync(domain);

    var found = await _repository.ResolveByUrlAsync("HTTPS://PORTAL.TEST.COM/");

    Assert.NotNull(found);
    Assert.Equal(domain.Id, found!.Id);
  }

  [Fact]
  public async Task ResolveByUrlAsync_WhenUrlInactive_ReturnsNull()
  {
    var domain = NewDomain();
    var url = domain.AddUrl("https://portal.test.com");
    domain.DeactivateUrl(url.Id);
    await _repository.AddAsync(domain);

    Assert.Null(await _repository.ResolveByUrlAsync("https://portal.test.com"));
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var domain = NewDomain();
    await _repository.AddAsync(domain);

    var updatedBy = Guid.NewGuid();
    domain.Deactivate(updatedBy);
    await _repository.UpdateAsync(domain);

    var found = await _repository.GetByIdAsync(domain.Id);
    Assert.False(found!.IsActive);
    Assert.Equal(updatedBy, found.UpdatedBy);
  }
}
