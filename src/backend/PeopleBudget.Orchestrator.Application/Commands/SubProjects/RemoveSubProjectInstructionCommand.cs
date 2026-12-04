using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record RemoveSubProjectInstructionCommand(string SubProjectId, string InstructionId) : IRequest<SubProjectDto>;
