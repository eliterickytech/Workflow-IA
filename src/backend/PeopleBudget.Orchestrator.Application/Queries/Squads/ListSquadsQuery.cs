using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Squads;

public record ListSquadsQuery(bool? IsActive = null, string? ProjectId = null) : IRequest<IReadOnlyList<SquadDto>>;
