using PeopleBudget.Orchestrator.AgentFramework.Approval;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Approval;

public class ApprovalWaiterRegistryTests
{
  private static ApprovalDecision Decision(Guid id, EApprovalDecisionKind kind)
    => new(id, kind, "reason", null, EApprovalDecidedBy.Human, DateTime.UtcNow);

  [Fact]
  public async Task WaitAsync_CompletedBeforeDeadline_ReturnsDecision()
  {
    var registry = new ApprovalWaiterRegistry();
    var id = Guid.NewGuid();

    var waiting = registry.WaitAsync(id, TimeSpan.FromSeconds(30), CancellationToken.None);

    while (!registry.TryComplete(Decision(id, EApprovalDecisionKind.Allow)))
      await Task.Delay(10);

    var decision = await waiting;
    Assert.NotNull(decision);
    Assert.Equal(EApprovalDecisionKind.Allow, decision!.Decision);
  }

  [Fact]
  public async Task WaitAsync_DeadlineExpires_ReturnsNull()
  {
    var registry = new ApprovalWaiterRegistry();

    var decision = await registry.WaitAsync(Guid.NewGuid(), TimeSpan.FromMilliseconds(30), CancellationToken.None);

    Assert.Null(decision);
  }

  [Fact]
  public void TryComplete_NoWaiter_ReturnsFalse()
  {
    var registry = new ApprovalWaiterRegistry();

    Assert.False(registry.TryComplete(Decision(Guid.NewGuid(), EApprovalDecisionKind.Allow)));
  }

  [Fact]
  public async Task TryComplete_AfterDeadline_ReturnsFalse()
  {
    var registry = new ApprovalWaiterRegistry();
    var id = Guid.NewGuid();

    var decision = await registry.WaitAsync(id, TimeSpan.FromMilliseconds(30), CancellationToken.None);
    Assert.Null(decision);

    Assert.False(registry.TryComplete(Decision(id, EApprovalDecisionKind.Allow)));
  }
}
