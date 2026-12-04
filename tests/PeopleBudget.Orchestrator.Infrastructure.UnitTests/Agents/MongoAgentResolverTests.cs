using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.Agents;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Agents;

// MongoAgentResolver carrega o cache via .Find (extension, nao mockavel). O ramo
// unit-testavel sem Mongo e o input em branco, que retorna (null, "") sem tocar o cache.
public class MongoAgentResolverTests
{
  private readonly IMongoDatabase _db = Substitute.For<IMongoDatabase>();

  public MongoAgentResolverTests()
  {
    _db.GetCollection<BsonDocument>("agents").Returns(Substitute.For<IMongoCollection<BsonDocument>>());
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task ResolveAsync_BlankInput_ReturnsEmpty(string? input)
  {
    var resolver = new MongoAgentResolver(_db);

    var (agentId, agentName) = await resolver.ResolveAsync(input!);

    Assert.Null(agentId);
    Assert.Equal(string.Empty, agentName);
  }
}
