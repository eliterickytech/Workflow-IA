using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions.Gates;

public record DecideExecutionGateCommand(
  Guid GateId,
  string Verdict,
  string? Comment,
  Guid DecidedBy, IReadOnlyList<string>? ApprovedCriterionIds = null) : IRequest<ExecutionGateDto>;
