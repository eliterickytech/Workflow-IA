using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public record ReplaceAgentKnowledgeScopesCommand(string Id, ReplaceAgentKnowledgeScopesRequest Request, Guid ActorUserId) : IRequest<AgentDto>;
