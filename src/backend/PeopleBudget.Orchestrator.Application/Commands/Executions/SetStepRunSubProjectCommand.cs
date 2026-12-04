using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Correcao manual via Portal Admin: define o sub-projeto de um stepRun ja
/// registrado quando o agente esqueceu de passar `--sub-project-name`.
/// Resolve <see cref="SubProjectName"/> -> SubProjectId via lookup case-insensitive.
/// </summary>
public record SetStepRunSubProjectCommand(
  Guid ExecutionId,
  Guid StepRunId,
  string? SubProjectName) : IRequest<ExecutionDto>;
