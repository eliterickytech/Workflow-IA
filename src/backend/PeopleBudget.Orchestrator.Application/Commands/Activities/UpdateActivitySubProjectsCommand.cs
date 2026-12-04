using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Activities;

/// <summary>
/// Architect atualiza a lista de SubProjects impactados na Activity quando
/// IMPACTO for declarado (Round 1 da Mesa Redonda no fluxo SDD).
/// Replace, nao merge.
/// </summary>
public record UpdateActivitySubProjectsCommand(
  string ActivityId,
  List<string> SubProjectIds,
  Guid UpdatedBy) : IRequest<ActivityDto>;
