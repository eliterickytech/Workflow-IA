using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public record ReplaceAgentOutputsCommand(string Id, ReplaceAgentOutputsRequest Request, Guid ActorUserId) : IRequest<AgentDto>;
