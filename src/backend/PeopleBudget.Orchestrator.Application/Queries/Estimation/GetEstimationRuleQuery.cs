using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Estimation;

public record GetEstimationRuleQuery(Guid ProjectId) : IRequest<EstimationRuleDto>;
