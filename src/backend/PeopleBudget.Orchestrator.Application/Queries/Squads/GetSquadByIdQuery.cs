using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Squads;

public record GetSquadByIdQuery(string Id) : IRequest<SquadDto>;
