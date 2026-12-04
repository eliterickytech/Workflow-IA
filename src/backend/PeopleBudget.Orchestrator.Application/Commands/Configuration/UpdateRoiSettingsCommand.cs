using MediatR;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Configuration;

public record UpdateRoiSettingsCommand(UpdateRoiSettingsRequest Request, Guid ActorUserId, Guid ProjectId) : IRequest<RoiSettingsDto>;
