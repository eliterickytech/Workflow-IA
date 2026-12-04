using MediatR;
using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Hooks;

/// <summary>Registra um hook-event na colecao `hook_events` (RIC-51). Usado pelo
/// endpoint global POST /api/hook-events — sessoes livres, sem execucao.</summary>
public record RecordGlobalHookEventCommand(
  string HookName,
  string Status,
  string? Output = null,
  string? Error = null,
  DateTime? StartedAt = null,
  DateTime? CompletedAt = null,
  string? SessionId = null,
  string? ExecutionId = null,
  string? ActorUserId = null,
  Guid? ProjectId = null) : IRequest<Unit>;

public class RecordGlobalHookEventCommandHandler : IRequestHandler<RecordGlobalHookEventCommand, Unit>
{
  private readonly IHookEventRepository _repository;

  public RecordGlobalHookEventCommandHandler(IHookEventRepository repository)
  {
    _repository = repository;
  }

  public async Task<Unit> Handle(RecordGlobalHookEventCommand cmd, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(cmd.HookName))
      throw new ArgumentException("HookName is required.", nameof(cmd.HookName));
    if (string.IsNullOrWhiteSpace(cmd.Status))
      throw new ArgumentException("Status is required.", nameof(cmd.Status));

    var ev = HookEvent.Create(
      cmd.HookName, cmd.Status, cmd.Output, cmd.Error,
      cmd.StartedAt, cmd.CompletedAt, cmd.ExecutionId, cmd.SessionId, cmd.ActorUserId, cmd.ProjectId);
    await _repository.AddAsync(ev, ct);
    return Unit.Value;
  }
}
