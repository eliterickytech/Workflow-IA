using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public record FailExecutionCommand(
  Guid ExecutionId,
  string Reason,
  DateTime? EndedAt = null,
  string? FinalVerdict = null,
  string? ActorUserId = null,
  string? ActorEmail = null) : IRequest<ExecutionDto>;
