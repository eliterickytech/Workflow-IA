using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public sealed class KiroSessionJournalTests
{
  [Fact]
  public async Task CompletedSessionAndDeliveredPartsSurviveNewWorkerObjects()
  {
    var storage = new Storage();
    var journal = new KiroSessionJournal(storage);
    var first = await journal.OpenAsync("execution:step1", ".", default);
    var running = await journal.BeginAsync(first, "task", "auto", "hash", default);
    await journal.SaveAsync(running with { Status = "Completed", ExternalSessionId = "sess_example", ContextFingerprint = "hash" }, default);
    var conversations = new CliConversationStore(journal);
    await conversations.SaveDeliveredAsync("execution:step1", ".", ["context-a"], default);
    var restored = await new CliConversationStore(new KiroSessionJournal(storage)).RestoreAsync("execution:step1", ".", default);
    Assert.Equal(first.ConversationId, restored.Conversation.Id);
    Assert.False(restored.Conversation.IsNew);
    Assert.Contains("context-a", restored.Parts);
    var persisted = await new KiroSessionJournal(storage).OpenAsync("execution:step1", ".", default);
    Assert.Equal("sess_example", persisted.ExternalSessionId);
    Assert.Equal("hash", persisted.ContextFingerprint);
  }

  [Theory]
  [InlineData("Starting")]
  [InlineData("Running")]
  [InlineData("Uncertain")]
  public async Task TimeoutOrWorkerRestartConsultsExistingStateAndDoesNotStartAnotherTurn(string status)
  {
    var storage = new Storage();
    var journal = new KiroSessionJournal(storage);
    var first = await journal.OpenAsync("timeout", ".", default);
    await journal.SaveAsync(first with { Status = status }, default);
    var restarted = new KiroSessionJournal(storage);
    var restored = await restarted.OpenAsync("timeout", ".", default);
    await Assert.ThrowsAsync<InvalidOperationException>(() => restarted.BeginAsync(restored, "same task", "auto", "hash", default));
    Assert.Equal(status, (await storage.GetAsync(first.Id, default))!.Status);
  }

  [Fact]
  public async Task SameOperationReturnsSavedResultWithoutNewStart()
  {
    var journal = new KiroSessionJournal(new Storage());
    var first = await journal.OpenAsync("dedup", ".", default);
    var running = await journal.BeginAsync(first, "task", "auto", "hash", default);
    var result = new CliRunResult("process", 0, "completed", TimeSpan.Zero, ProviderSessionId: "sess_1", ProviderCredits: 0.25m);
    var completed = await journal.SaveAsync(running with { Status = "Completed", ExternalSessionId = "sess_1", Result = result }, default);
    var duplicate = await journal.BeginAsync(completed, "task", "auto", "hash", default);
    Assert.Equal(completed.Revision, duplicate.Revision);
    Assert.Same(result, duplicate.Result);
  }

  [Fact]
  public async Task NewInvocationMayContinueTheSamePromptWithoutReturningAnOldAnswer()
  {
    var journal = new KiroSessionJournal(new Storage());
    var first = await journal.OpenAsync("turns", ".", default);
    var running = await journal.BeginAsync(first, "continue", "auto", "hash", default, "turn-a");
    var completed = await journal.SaveAsync(running with { Status = "Completed", ExternalSessionId = "sess_1",
      Result = new("p", 0, "answer-a", TimeSpan.Zero) }, default);
    var next = await journal.BeginAsync(completed, "continue", "auto", "hash", default, "turn-b");
    Assert.Equal("Starting", next.Status);
    Assert.Null(next.Result);
    Assert.Equal("sess_1", next.ExternalSessionId);
  }

  [Fact]
  public async Task ChannelsNeverShareTheSameSession()
  {
    var journal = new KiroSessionJournal(new Storage());
    using (new CliExecutionTargetScope("Local")) await journal.OpenAsync("binding", ".", default);
    using (new CliExecutionTargetScope("Remote"))
      await Assert.ThrowsAsync<InvalidOperationException>(() => journal.OpenAsync("binding", ".", default));
  }

  [Fact]
  public async Task RepositoryAndUserBindingsAreVerified()
  {
    var journal = new KiroSessionJournal(new Storage());
    using (CliSessionUserScope.Begin(Guid.NewGuid(), Guid.NewGuid())) await journal.OpenAsync("binding", ".", default);
    using (CliSessionUserScope.Begin(Guid.NewGuid(), Guid.NewGuid()))
      await Assert.ThrowsAsync<InvalidOperationException>(() => journal.OpenAsync("binding", ".", default));
  }

  [Fact]
  public async Task StaleWriterCannotOverwriteNativeIdOrState()
  {
    var journal = new KiroSessionJournal(new Storage());
    var first = await journal.OpenAsync("race", ".", default);
    var updated = await journal.SaveAsync(first with { ExternalSessionId = "sess_real" }, default);
    await Assert.ThrowsAsync<InvalidOperationException>(() => journal.SaveAsync(first with { ExternalSessionId = "sess_wrong" }, default));
    Assert.Equal("sess_real", (await journal.OpenAsync("race", ".", default)).ExternalSessionId);
  }

  private sealed class Storage : ICliDurableSessionStore
  {
    private readonly Dictionary<Guid, CliDurableSession> _sessions = new();
    public Task<CliDurableSession?> GetAsync(Guid id, CancellationToken ct)
    {
      lock (_sessions) return Task.FromResult(_sessions.GetValueOrDefault(id));
    }
    public Task<bool> SaveAsync(CliDurableSession session, long expectedRevision, CancellationToken ct)
    {
      lock (_sessions)
      {
        if ((_sessions.GetValueOrDefault(session.Id)?.Revision ?? 0) != expectedRevision) return Task.FromResult(false);
        _sessions[session.Id] = session;
        return Task.FromResult(true);
      }
    }
  }
}
