using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record ReorderSubProjectInstructionsCommand(string SubProjectId, ReorderSubProjectInstructionsRequest Request) : IRequest<SubProjectDto>;
