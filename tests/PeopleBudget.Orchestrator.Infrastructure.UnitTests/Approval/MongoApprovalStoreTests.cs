using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
using PeopleBudget.Orchestrator.Infrastructure.Approval;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Approval;

[Collection("mongo")]
public class MongoApprovalStoreTests
{
  private readonly MongoApprovalStore _store;

  public MongoApprovalStoreTests(MongoFixture fixture)
  {
    fixture.Reset<ApprovalDocument>("approval_requests");
    _store = new MongoApprovalStore(fixture.Database);
  }

  private static ApprovalRequest NewRequest(Guid? id = null)
    => new(
      id ?? Guid.NewGuid(),
      EApprovalLevel.Tool,
      EApprovalRoute.Cli,
      "claude",
      "WF",
      "1.0",
      "expert-developer",
      Guid.NewGuid(),
      Guid.NewGuid(),
      Guid.NewGuid(),
      "C:/x",
      "Bash",
      new Dictionary<string, object?> { ["command"] = "git push" },
      null);

  [Fact]
  public async Task SaveAsync_ThenGetById_RoundTrips()
  {
    var request = NewRequest();

    await _store.SaveAsync(request, CancellationToken.None);
    var found = await _store.GetAsync(request.RequestId, CancellationToken.None);

    Assert.NotNull(found);
    Assert.Equal(request.RequestId, found!.RequestId);
    Assert.Equal(EApprovalLevel.Tool, found.Level);
    Assert.Equal(EApprovalRoute.Cli, found.Route);
    Assert.Equal("claude", found.CliTool);
    Assert.Equal("expert-developer", found.AgentName);
    Assert.Equal(request.ActivityId, found.ActivityId);
    Assert.Equal(request.SessionId, found.SessionId);
    Assert.Equal("Bash", found.ToolName);
    Assert.Equal("git push", ((JsonElement)found.ToolInput!["command"]!).GetString());
  }

  [Fact]
  public async Task SaveAsync_ThenListPending_ContainsRequest()
  {
    var request = NewRequest();

    await _store.SaveAsync(request, CancellationToken.None);

    var pending = await _store.ListPendingAsync(CancellationToken.None);
    Assert.Contains(pending, item => item.RequestId == request.RequestId);
  }

  [Fact]
  public async Task ResolveAsync_ThenListPending_ExcludesRequest()
  {
    var request = NewRequest();
    await _store.SaveAsync(request, CancellationToken.None);

    await _store.ResolveAsync(
      new ApprovalDecision(
        request.RequestId, EApprovalDecisionKind.Allow, "ok", null, EApprovalDecidedBy.Human, DateTime.UtcNow),
      CancellationToken.None);

    var pending = await _store.ListPendingAsync(CancellationToken.None);
    Assert.DoesNotContain(pending, item => item.RequestId == request.RequestId);
  }

  [Fact]
  public async Task GetAsync_UnknownId_ReturnsNull()
  {
    var found = await _store.GetAsync(Guid.NewGuid(), CancellationToken.None);
    Assert.Null(found);
  }
}
