using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.SubProjects;

public record SetSubProjectStackKeyCommand(string SubProjectId, SetSubProjectStackKeyRequest Request) : IRequest<SubProjectDto>;
