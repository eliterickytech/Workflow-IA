using PeopleBudget.Orchestrator.Application.Commands.Hooks;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Hooks;

// RIC-51/HOOKS-2: registro global (sessao livre) POST /api/hook-events.
public class RecordGlobalHookEventCommandTests
{
  private readonly IHookEventRepository _repo = Substitute.For<IHookEventRepository>();

  [Fact]
  public async Task Handle_BlankHookName_ThrowsArgumentException()
  {
    var sut = new RecordGlobalHookEventCommandHandler(_repo);

    await Assert.ThrowsAsync<ArgumentException>(
      () => sut.Handle(new RecordGlobalHookEventCommand(" ", "ok"), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_BlankStatus_ThrowsArgumentException()
  {
    var sut = new RecordGlobalHookEventCommandHandler(_repo);

    await Assert.ThrowsAsync<ArgumentException>(
      () => sut.Handle(new RecordGlobalHookEventCommand("secret_scan", "  "), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_Valid_PersistsHookEvent_WithFields()
  {
    var sut = new RecordGlobalHookEventCommandHandler(_repo);

    await sut.Handle(
      new RecordGlobalHookEventCommand(
        "branch_name_guard", "block", "msg", null, null, null, "sess-9", null, "user-9"),
      CancellationToken.None);

    await _repo.Received(1).AddAsync(
      Arg.Is<HookEvent>(h =>
        h.HookName == "branch_name_guard"
        && h.Status == "block"
        && h.SessionId == "sess-9"
        && h.ActorUserId == "user-9"
        && h.ExecutionId == null),
      Arg.Any<CancellationToken>());
  }
}
