using PeopleBudget.Orchestrator.Infrastructure.Realtime;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Realtime;

// NullRealtimeNotifier e a implementacao no-op usada em hosts sem SignalR.
public class NullRealtimeNotifierTests
{
  [Fact]
  public async Task ExecutionChangedAsync_IsNoOpAndCompletesSuccessfully()
  {
    var notifier = new NullRealtimeNotifier();

    var task = notifier.ExecutionChangedAsync("execution.created", null!);
    await task;

    Assert.True(task.IsCompletedSuccessfully);
  }
}
