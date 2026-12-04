using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoPromptTemplateRepository. Colecao "prompt_templates".
[Collection("mongo")]
public class MongoPromptTemplateRepositoryTests
{
  private readonly MongoPromptTemplateRepository _repository;

  public MongoPromptTemplateRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<PromptTemplate>("prompt_templates");
    _repository = new MongoPromptTemplateRepository(fixture.Database);
  }

  private static PromptTemplate NewTemplate(string name = "architect-prompt")
    => PromptTemplate.Create(name, "conteudo do prompt", Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var template = NewTemplate();

    await _repository.AddAsync(template);
    var found = await _repository.GetByIdAsync(template.Id);

    Assert.NotNull(found);
    Assert.Equal(template.Id, found!.Id);
    Assert.Equal("architect-prompt", found.Name);
    Assert.Equal("conteudo do prompt", found.Content);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(PromptTemplateId.CreateNew()));
  }

  [Fact]
  public async Task GetByNameAsync_ReturnsActiveMatch()
  {
    await _repository.AddAsync(NewTemplate("dev-prompt"));
    await _repository.AddAsync(NewTemplate("architect-prompt"));

    var found = await _repository.GetByNameAsync("dev-prompt");

    Assert.NotNull(found);
    Assert.Equal("dev-prompt", found!.Name);
  }

  [Fact]
  public async Task ListActiveAsync_ReturnsOnlyActiveSortedByName()
  {
    await _repository.AddAsync(NewTemplate("zeta"));
    var inactive = NewTemplate("alpha");
    inactive.Deactivate(Guid.NewGuid());
    await _repository.AddAsync(inactive);

    var result = await _repository.ListActiveAsync();

    Assert.Single(result);
    Assert.Equal("zeta", result[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var template = NewTemplate();
    await _repository.AddAsync(template);

    template.Update("renamed", "novo conteudo", Guid.NewGuid(), version: "v2");
    await _repository.UpdateAsync(template);

    var found = await _repository.GetByIdAsync(template.Id);
    Assert.Equal("renamed", found!.Name);
    Assert.Equal("novo conteudo", found.Content);
    Assert.Equal("v2", found.Version);
  }
}
