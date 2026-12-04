using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Agents;

public record ReplaceAgentFieldsCommand(string Id, ReplaceAgentFieldsRequest Request, Guid ActorUserId) : IRequest<AgentDto>;
