using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Configuration;

public record UpdateEstimationRuleCommand(
  UpdateEstimationRuleRequest Request,
  Guid ActorUserId,
  Guid ProjectId) : IRequest<EstimationRuleDto>;
