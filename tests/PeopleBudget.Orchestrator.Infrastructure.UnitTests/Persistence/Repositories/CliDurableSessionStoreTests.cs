using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

[Collection("mongo")]
public sealed class CliDurableSessionStoreTests(MongoFixture fixture)
{
  [Fact]
  public async Task ExecutionRequestIdAndFingerprintSurviveMongoRoundTripAndDuplicateInsertIsExplicit()
  {
    var events = NSubstitute.Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Events.IDomainEventDispatcher>();
    var repository = new MongoWorkflowExecutionRepository(fixture.Database, events);
    var requestId = Guid.NewGuid();
    var execution = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowExecution.Enqueue(
      new(Guid.NewGuid()), "sprint", "activity", "context", [], requestId: requestId, clientRequestFingerprint: "request-fingerprint");
    await repository.AddAsync(execution);
    var restored = await new MongoWorkflowExecutionRepository(fixture.Database, events).GetByIdAsync(requestId);
    Assert.NotNull(restored);
    Assert.Equal("request-fingerprint", restored.ClientRequestFingerprint);
    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DuplicateExecutionException>(() => repository.AddAsync(execution));
  }

  [Fact]
  public async Task PersistsCsUuidAndUsesAtomicRevisionWithoutReplacingOtherOwner()
  {
    var firstStore = new MongoCliDurableSessionStore(fixture.Database);
    var state = new CliDurableSession { Id = Guid.NewGuid(), ConversationId = Guid.NewGuid(), Revision = 1,
      ExternalSessionId = "sess_1", Channel = "Remote", Executor = "worker-test", UserId = Guid.NewGuid(),
      Transfer = CliExecutionTransfer.PortalSnapshot(["authorized-skill"]),
      Result = new("run", 0, "result", TimeSpan.FromSeconds(1), ProviderCredits: 0.25m) };
    Assert.True(await firstStore.SaveAsync(state, 0, default));
    Assert.False(await firstStore.SaveAsync(state, 0, default));
    var restarted = new MongoCliDurableSessionStore(fixture.Database);
    var restored = await restarted.GetAsync(state.Id, default);
    Assert.NotNull(restored);
    Assert.Equal("Remote", restored.Channel);
    Assert.Equal("sess_1", restored.ExternalSessionId);
    Assert.False(restored.Transfer!.SharedFilesystem);
    Assert.Equal("authorized-skill", Assert.Single(restored.Transfer.AuthorizedSkills));
    Assert.Equal(0.25m, restored.Result!.ProviderCredits);
    var attempts = await Task.WhenAll(restarted.SaveAsync(state with { Revision = 2, Status = "Running" }, 1, default),
      restarted.SaveAsync(state with { Revision = 2, Status = "Failed" }, 1, default));
    Assert.Single(attempts, success => success);
    var raw = await fixture.Database.GetCollection<BsonDocument>("cli_durable_sessions")
      .Find(new BsonDocument("_id", new BsonBinaryData(state.Id, GuidRepresentation.CSharpLegacy))).SingleAsync();
    Assert.Equal(BsonBinarySubType.UuidLegacy, raw["_id"].AsBsonBinaryData.SubType);
    Assert.Equal(BsonBinarySubType.UuidLegacy, raw["conversationId"].AsBsonBinaryData.SubType);
  }
}
