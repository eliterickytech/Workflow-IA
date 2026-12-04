using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

[Collection("mongo")]
public class ExecutionProgressStoreTests(MongoFixture fixture)
{
  [Fact]
  public async Task AtualizacoesConcorrentesPreservamRamosEIsolamExecucoes()
  {
    var store = new MongoExecutionProgressStore(fixture.Database);
    var executionId = Guid.NewGuid();
    var now = DateTime.UtcNow;
    ExecutionProgressSnapshot Run(string id) => new(id, executionId.ToString("D"), 1, "Backend",
      now, now, null, "Running", "LoadingInstructions", null, null, null, 0, null,
      [new("LoadingInstructions", now, null)]) { Sequence = 1 };
    await Task.WhenAll(store.SaveAsync(Run("a"), default), store.SaveAsync(Run("b"), default));
    await store.SaveAsync(Run("a") with { Status = "Finished", EndedAt = now.AddSeconds(2), ToolCalls = 3, Sequence = 2 }, default);
    await store.SaveAsync(Run("a"), default);

    var loaded = await store.GetAsync(executionId, default);
    Assert.Equal(2, loaded.Count);
    Assert.Equal(3, loaded.Single(r => r.RunId == "a").ToolCalls);
    Assert.Equal(2, loaded.Single(r => r.RunId == "a").Sequence);
    Assert.Equal("Running", loaded.Single(r => r.RunId == "b").Status);
    Assert.Empty(await store.GetAsync(Guid.NewGuid(), default));
    var raw = await fixture.Database.GetCollection<BsonDocument>("execution_progress")
      .Find(new BsonDocument("_id", executionId.ToString("D"))).SingleAsync();
    Assert.True(raw.Contains("runs"));
  }
}
