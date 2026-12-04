using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Technologies;

public record ListTechnologiesQuery(bool? IsActive = null, Guid? ProjectId = null) : IRequest<IReadOnlyList<TechnologyDto>>;
