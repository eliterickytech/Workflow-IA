using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Atualiza o projeto pai (ProjectId + ProjectName) de uma execucao via nome.
/// Usado quando start-activity foi chamado sem `--project-name`, ou para corrigir.
/// Nome desconhecido -> erro 400 (vs RegisterTracking que silenciosamente ignora,
/// pois o ciclo de vida nao pode falhar).
/// </summary>
public record SetExecutionProjectCommand(
  Guid ExecutionId,
  string ProjectName) : IRequest<ExecutionDto>;
