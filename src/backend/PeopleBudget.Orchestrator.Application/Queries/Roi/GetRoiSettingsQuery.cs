using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Roi;

public record GetRoiSettingsQuery(Guid ProjectId) : IRequest<RoiSettingsDto>;
