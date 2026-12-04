using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Approval;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using MsOptions = Microsoft.Extensions.Options.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Approval;

public class ApprovalServiceTests
{
  private readonly IApprovalPolicy _policy = Substitute.For<IApprovalPolicy>();
  private readonly InMemoryApprovalStore _store = new();
  private readonly ApprovalWaiterRegistry _registry = new();

  private ApprovalService NewService(TimeSpan timeout)
    => new(
      _policy,
      _store,
      _registry,
      MsOptions.Create(new ApprovalOptions { HumanGateTimeout = timeout }),
      NullLogger<ApprovalService>.Instance);

  private static ApprovalRequest NewRequest(Guid? id = null)
    => new(
      id ?? Guid.NewGuid(),
      EApprovalLevel.Tool,
      EApprovalRoute.Cli,
      "claude",
      "WF",
      "1.0",
      "expert-developer",
      null,
      null,
      Guid.NewGuid(),
      "C:/x",
      "Bash",
      new Dictionary<string, object?> { ["command"] = "git push" },
      null);

  [Fact]
  public async Task RequestAsync_PolicyDeny_ReturnsDeny_DecidedByPolicy()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Deny);
    var request = NewRequest();

    var decision = await NewService(TimeSpan.FromSeconds(30)).RequestAsync(request, CancellationToken.None);

    Assert.Equal(EApprovalDecisionKind.Deny, decision.Decision);
    Assert.Equal(EApprovalDecidedBy.Policy, decision.DecidedBy);
    Assert.Empty(await _store.ListPendingAsync(CancellationToken.None));
  }

  [Fact]
  public async Task RequestAsync_PolicyAllow_ReturnsAllow_DecidedByPolicy()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Allow);
    var request = NewRequest();

    var decision = await NewService(TimeSpan.FromSeconds(30)).RequestAsync(request, CancellationToken.None);

    Assert.Equal(EApprovalDecisionKind.Allow, decision.Decision);
    Assert.Equal(EApprovalDecidedBy.Policy, decision.DecidedBy);
  }

  [Fact]
  public async Task RequestAsync_Ask_HumanAllows_ReturnsAllow_DecidedByHuman()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Ask);
    var service = NewService(TimeSpan.FromSeconds(30));
    var request = NewRequest();

    var pending = service.RequestAsync(request, CancellationToken.None);

    var submitted = false;
    for (var attempt = 0; attempt < 100 && !submitted; attempt++)
    {
      submitted = await service.SubmitDecisionAsync(
        request.RequestId, EApprovalDecisionKind.Allow, "ok", null, CancellationToken.None);
      if (!submitted)
        await Task.Delay(10);
    }

    Assert.True(submitted);
    var decision = await pending;
    Assert.Equal(EApprovalDecisionKind.Allow, decision.Decision);
    Assert.Equal(EApprovalDecidedBy.Human, decision.DecidedBy);
  }

  [Fact]
  public async Task RequestAsync_Ask_HumanDenies_ReturnsDeny_DecidedByHuman()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Ask);
    var service = NewService(TimeSpan.FromSeconds(30));
    var request = NewRequest();

    var pending = service.RequestAsync(request, CancellationToken.None);

    var submitted = false;
    for (var attempt = 0; attempt < 100 && !submitted; attempt++)
    {
      submitted = await service.SubmitDecisionAsync(
        request.RequestId, EApprovalDecisionKind.Deny, "no", null, CancellationToken.None);
      if (!submitted)
        await Task.Delay(10);
    }

    Assert.True(submitted);
    var decision = await pending;
    Assert.Equal(EApprovalDecisionKind.Deny, decision.Decision);
    Assert.Equal(EApprovalDecidedBy.Human, decision.DecidedBy);
  }

  [Fact]
  public async Task RequestAsync_Ask_Timeout_ReturnsDeny_DecidedByTimeout()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Ask);
    var request = NewRequest();

    var decision = await NewService(TimeSpan.FromMilliseconds(50)).RequestAsync(request, CancellationToken.None);

    Assert.Equal(EApprovalDecisionKind.Deny, decision.Decision);
    Assert.Equal(EApprovalDecidedBy.Timeout, decision.DecidedBy);
  }

  [Fact]
  public async Task SubmitDecisionAsync_NoPendingWaiter_ReturnsFalse()
  {
    var service = NewService(TimeSpan.FromSeconds(30));

    var submitted = await service.SubmitDecisionAsync(
      Guid.NewGuid(), EApprovalDecisionKind.Allow, null, null, CancellationToken.None);

    Assert.False(submitted);
  }

  [Fact]
  public async Task RequestAsync_Ask_WhilePending_IsListed_ThenResolvedNotListed()
  {
    _policy.Evaluate(Arg.Any<ApprovalRequest>()).Returns(EApprovalPolicyOutcome.Ask);
    var service = NewService(TimeSpan.FromSeconds(30));
    var request = NewRequest();

    var pending = service.RequestAsync(request, CancellationToken.None);

    var listedWhilePending = false;
    for (var attempt = 0; attempt < 100 && !listedWhilePending; attempt++)
    {
      listedWhilePending = (await service.ListPendingAsync(CancellationToken.None))
        .Any(item => item.RequestId == request.RequestId);
      if (!listedWhilePending)
        await Task.Delay(10);
    }

    Assert.True(listedWhilePending);

    while (!await service.SubmitDecisionAsync(request.RequestId, EApprovalDecisionKind.Allow, null, null, CancellationToken.None))
      await Task.Delay(10);
    await pending;

    Assert.DoesNotContain(
      await service.ListPendingAsync(CancellationToken.None),
      item => item.RequestId == request.RequestId);
  }
}
