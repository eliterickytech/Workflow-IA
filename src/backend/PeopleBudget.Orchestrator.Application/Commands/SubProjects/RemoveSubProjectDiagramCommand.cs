using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record RemoveSubProjectDiagramCommand(string SubProjectId, string DiagramId) : IRequest<SubProjectDto>;
