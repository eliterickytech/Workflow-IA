using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Tools;

public class ProductDatabaseFullExplainTests
{
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task PreservesTheActualFindShapeAndUsesExplicitVerbosity(bool executionStats)
  {
    var client = Substitute.For<IMongoClient>();
    var database = Substitute.For<IMongoDatabase>();
    client.GetDatabase("test", Arg.Any<MongoDatabaseSettings>()).Returns(database);
    BsonDocument? command = null;
    database.RunCommandAsync(Arg.Any<Command<BsonDocument>>(), Arg.Any<ReadPreference>(), Arg.Any<CancellationToken>())
      .Returns(c =>
      {
        command = c.Arg<Command<BsonDocument>>().Render(BsonSerializer.SerializerRegistry).Document;
        return Task.FromResult(new BsonDocument("ok", 1));
      });
    var service = new ProductDatabaseReadService(client, ["test"], "test");
    await service.ExplainQueryAsync(new("Employee", "test", "{\"Active\":true}", "{\"Name\":1}", "{\"Name\":1}",
      Limit: 30, Skip: 60, CollationJson: "{\"locale\":\"pt\"}", HintJson: "{\"Name\":1}", ExecutionStats: executionStats));
    Assert.NotNull(command);
    Assert.Equal(executionStats ? "executionStats" : "queryPlanner", command["verbosity"].AsString);
    var find = command["explain"].AsBsonDocument;
    Assert.Equal(30, find["limit"].AsInt32);
    Assert.Equal(60, find["skip"].AsInt32);
    Assert.True(find["filter"]["Active"].AsBoolean);
    Assert.Equal(1, find["projection"]["Name"].AsInt32);
    Assert.Equal("pt", find["collation"]["locale"].AsString);
    Assert.Equal(1, find["hint"]["Name"].AsInt32);
    Assert.Equal(executionStats ? 15000 : 5000, find["maxTimeMS"].AsInt32);
  }

  [Fact]
  public async Task ExplainDoesNotAppendAnArtificialLimitToThePipeline()
  {
    var client = Substitute.For<IMongoClient>();
    var database = Substitute.For<IMongoDatabase>();
    client.GetDatabase("test", Arg.Any<MongoDatabaseSettings>()).Returns(database);
    BsonDocument? command = null;
    database.RunCommandAsync(Arg.Any<Command<BsonDocument>>(), Arg.Any<ReadPreference>(), Arg.Any<CancellationToken>())
      .Returns(c =>
      {
        command = c.Arg<Command<BsonDocument>>().Render(BsonSerializer.SerializerRegistry).Document;
        return Task.FromResult(new BsonDocument("ok", 1));
      });
    var service = new ProductDatabaseReadService(client, ["test"], "test");
    await service.ExplainQueryAsync(new("Employee", PipelineJson: "[{\"$match\":{\"Active\":true}}]"));
    Assert.Single(command!["explain"]["pipeline"].AsBsonArray);
  }

  [Theory]
  [InlineData("[{\"$out\":\"Employee\"}]")]
  [InlineData("[{\"$match\":{\"$where\":\"return true\"}}]")]
  public async Task ForbiddenOperationsNeverReachTheDatabase(string pipeline)
  {
    var client = Substitute.For<IMongoClient>();
    var service = new ProductDatabaseReadService(client, ["test"], "test");
    await Assert.ThrowsAsync<ArgumentException>(() => service.ExplainQueryAsync(new("Employee", PipelineJson: pipeline)));
    client.DidNotReceiveWithAnyArgs().GetDatabase(default!, default);
  }
}
