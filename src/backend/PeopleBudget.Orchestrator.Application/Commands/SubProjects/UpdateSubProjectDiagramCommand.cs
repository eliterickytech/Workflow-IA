using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record UpdateSubProjectDiagramCommand(string SubProjectId, string DiagramId, UpdateSubProjectDiagramRequest Request) : IRequest<SubProjectDto>;
