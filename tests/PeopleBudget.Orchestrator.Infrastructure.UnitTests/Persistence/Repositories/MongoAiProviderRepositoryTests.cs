using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoAiProviderRepository. Colecao "llm_providers".
[Collection("mongo")]
public class MongoAiProviderRepositoryTests
{
  private readonly MongoFixture _fixture;
  private readonly MongoAiProviderRepository _repository;

  public MongoAiProviderRepositoryTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<AiProvider>("llm_providers");
    _repository = new MongoAiProviderRepository(fixture.Database);
  }

  // A chave de API saiu do provider (agora fica no vinculo do usuario, cifrada).
  // Create(name, baseUrl?, isDefault).
  private static AiProvider NewProvider(string name = "OpenAI", bool isDefault = false)
    => AiProvider.Create(name, "https://api", isDefault);

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var provider = NewProvider();

    await _repository.AddAsync(provider);
    var found = await _repository.GetByIdAsync(provider.Id);

    Assert.NotNull(found);
    Assert.Equal(provider.Id, found!.Id);
    Assert.Equal("OpenAI", found.Name);
    Assert.True(found.IsActive);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(AiProviderId.CreateNew()));
  }

  [Fact]
  public async Task GetDefaultAsync_ReturnsDefaultProvider()
  {
    await _repository.AddAsync(NewProvider("Secondary"));
    await _repository.AddAsync(NewProvider("Primary", isDefault: true));

    var found = await _repository.GetDefaultAsync();

    Assert.NotNull(found);
    Assert.Equal("Primary", found!.Name);
  }

  [Fact]
  public async Task GetDefaultAsync_FallsBackToFirstActive()
  {
    // Sem provider marcado como default: cai no primeiro ativo.
    await _repository.AddAsync(NewProvider("Only"));

    var found = await _repository.GetDefaultAsync();

    Assert.NotNull(found);
    Assert.Equal("Only", found!.Name);
  }

  [Fact]
  public async Task GetDefaultAsync_WhenEmpty_ReturnsNull()
  {
    Assert.Null(await _repository.GetDefaultAsync());
  }

  [Fact]
  public async Task UpdateAsync_ReplacesDocument()
  {
    var provider = NewProvider();
    await _repository.AddAsync(provider);

    await _repository.UpdateAsync(provider);

    var found = await _repository.GetByIdAsync(provider.Id);
    Assert.NotNull(found);
    Assert.Equal("OpenAI", found!.Name);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task GetModelInputCostPer1MUsdAsync_WhenModelNameBlank_ReturnsNull(string modelName)
  {
    Assert.Null(await _repository.GetModelInputCostPer1MUsdAsync(modelName));
  }

  [Fact]
  public async Task GetModelInputCostPer1MUsdAsync_WhenModelUnknown_ReturnsNull()
  {
    await _repository.AddAsync(NewProvider());

    Assert.Null(await _repository.GetModelInputCostPer1MUsdAsync("nao-existe"));
  }

  [Fact]
  public async Task GetModelInputCostPer1MUsdAsync_FindsCostCaseInsensitive()
  {
    var provider = NewProvider();
    await _repository.AddAsync(provider);

    // Models nao tem factory publico; injeta o subdoc do modelo direto no array
    // "models" para exercitar o caminho de leitura do custo (Decimal128).
    var raw = _fixture.Database.GetCollection<BsonDocument>("llm_providers");
    var model = new BsonDocument
    {
      { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
      { "aiProviderId", new BsonBinaryData(provider.Id.Value, GuidRepresentation.CSharpLegacy) },
      { "name", "claude-opus-4" },
      { "displayName", "Claude Opus 4" },
      { "capabilities", new BsonArray() },
      { "isDefault", true },
      { "inputCostPer1MUsd", new BsonDecimal128(15m) },
      { "outputCostPer1MUsd", new BsonDecimal128(75m) },
    };
    await raw.UpdateOneAsync(
      new BsonDocument("_id", new BsonBinaryData(provider.Id.Value, GuidRepresentation.CSharpLegacy)),
      new BsonDocument("$push", new BsonDocument("models", model)));

    var cost = await _repository.GetModelInputCostPer1MUsdAsync("CLAUDE-OPUS-4");

    Assert.True(cost.HasValue);
    Assert.Equal(15m, cost!.Value);
  }
}
