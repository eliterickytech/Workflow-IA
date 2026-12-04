using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Technologies;

public record GetTechnologyByIdQuery(string Id) : IRequest<TechnologyDto>;
