using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using McpServerAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoMcpServerRepository. Colecao "mcp_servers".
[Collection("mongo")]
public class MongoMcpServerRepositoryTests
{
  private readonly MongoMcpServerRepository _repository;
  private readonly IMongoDatabase _database;

  public MongoMcpServerRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<McpServerAggregate>("mcp_servers");
    _database = fixture.Database;
    _repository = new MongoMcpServerRepository(fixture.Database);
  }

  private static McpServerAggregate NewServer(string name = "github", string transport = "stdio")
    => McpServerAggregate.Create(name, transport, "npx", null, null, null);

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var server = NewServer();

    await _repository.AddAsync(server);
    var found = await _repository.GetByIdAsync(server.Id);

    Assert.NotNull(found);
    Assert.Equal(server.Id, found!.Id);
    Assert.Equal("github", found.Name);
    Assert.Equal("stdio", found.Transport);
    Assert.Equal("npx", found.Command);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(McpServerId.CreateNew()));
  }

  [Fact]
  public async Task GetByNameAsync_ReturnsMatch()
  {
    await _repository.AddAsync(NewServer("linear"));
    await _repository.AddAsync(NewServer("github"));

    var found = await _repository.GetByNameAsync("linear");

    Assert.NotNull(found);
    Assert.Equal("linear", found!.Name);
  }

  [Fact]
  public async Task GetAllAsync_ReturnsOnlyActive()
  {
    await _repository.AddAsync(NewServer("active-one"));
    var inactive = NewServer("inactive-one");
    inactive.Deactivate();
    await _repository.AddAsync(inactive);

    var result = await _repository.GetAllAsync();

    Assert.Single(result);
    Assert.Equal("active-one", result[0].Name);
  }

  // RIC-94: doc legado com createdBy gravado como string nao-Guid (ex.: e-mail) NAO
  // pode derrubar a leitura com FormatException (500 em /api/mcp/servers).
  [Fact]
  public async Task ListAllAsync_ToleratesNonGuidCreatedBy_LegacyData()
  {
    await _repository.AddAsync(NewServer("legacy-mcp"));
    // Corrompe o createdBy para uma string invalida, como no dado legado.
    await _database.GetCollection<BsonDocument>("mcp_servers").UpdateOneAsync(
      Builders<BsonDocument>.Filter.Eq("name", "legacy-mcp"),
      Builders<BsonDocument>.Update.Set("createdBy", "legacy@email.com"));

    // Antes do fix, isto estourava System.FormatException.
    var all = await _repository.ListAllAsync();

    var found = Assert.Single(all);
    Assert.Equal("legacy-mcp", found.Name);
    Assert.Equal(Guid.Empty, found.CreatedBy);
  }

  [Fact]
  public async Task ListAllAsync_ReturnsAllSortedByName()
  {
    await _repository.AddAsync(NewServer("zeta"));
    var inactive = NewServer("alpha");
    inactive.Deactivate();
    await _repository.AddAsync(inactive);

    var result = await _repository.ListAllAsync();

    Assert.Equal(2, result.Count);
    Assert.Equal("alpha", result[0].Name);
    Assert.Equal("zeta", result[1].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var server = NewServer();
    await _repository.AddAsync(server);

    server.Update("github", "sse", "https://mcp.test", null, null, null, null);
    await _repository.UpdateAsync(server);

    var found = await _repository.GetByIdAsync(server.Id);
    Assert.Equal("sse", found!.Transport);
    Assert.Equal("https://mcp.test", found.ServerUrl);
  }

  // RIC-63 T07: auditoria do McpServer (antes inexistente) faz round-trip;
  // createdBy do Create persiste (CSUUID) e MarkUpdated bumpa updatedAt/updatedBy.
  [Fact]
  public async Task Audit_RoundTripsAndBumpsOnUpdate()
  {
    var actor = Guid.NewGuid();
    var server = McpServerAggregate.Create("audited", "stdio", "npx", null, null, null, createdBy: actor);
    await _repository.AddAsync(server);

    var created = await _repository.GetByIdAsync(server.Id);
    Assert.NotNull(created);
    Assert.Equal(actor, created!.CreatedBy);
    Assert.NotEqual(default, created.CreatedAt);
    Assert.Equal(created.CreatedAt, created.UpdatedAt);
    Assert.Null(created.UpdatedBy);

    server.MarkUpdated(actor);
    await _repository.UpdateAsync(server);

    var updated = await _repository.GetByIdAsync(server.Id);
    Assert.Equal(actor, updated!.UpdatedBy);
    Assert.True(updated.UpdatedAt >= updated.CreatedAt);
  }
}
