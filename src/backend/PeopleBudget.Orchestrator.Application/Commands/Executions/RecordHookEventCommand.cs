using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>Registra a execucao de um hook do harness (ma-hooks) como
/// ExecutionActionResult com ActionType="Hook". Target = nome do hook. Status =
/// ok / warn / block. Output = stdout/stderr resumido (max 2000 chars).</summary>
public record RecordHookEventCommand(
  Guid ExecutionId,
  string HookName,
  string Status,
  string? Output = null,
  string? Error = null,
  DateTime? StartedAt = null,
  DateTime? CompletedAt = null,
  string? ActorUserId = null,
  string? ActorEmail = null) : IRequest<ExecutionDto>;
