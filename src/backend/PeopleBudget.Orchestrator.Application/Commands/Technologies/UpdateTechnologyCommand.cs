using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Technology;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Technologies;

public record UpdateTechnologyCommand(string Id, UpdateTechnologyRequest Request, Guid ActorUserId) : IRequest<TechnologyDto>;
