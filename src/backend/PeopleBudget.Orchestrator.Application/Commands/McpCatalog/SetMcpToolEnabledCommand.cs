using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.McpCatalog;

public record SetMcpToolEnabledCommand(string ServerId, string ToolId, bool IsEnabled) : IRequest<McpServerDto>;
