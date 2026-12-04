using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record UpdateSubProjectInstructionCommand(string SubProjectId, string InstructionId, UpdateSubProjectInstructionRequest Request) : IRequest<SubProjectDto>;
