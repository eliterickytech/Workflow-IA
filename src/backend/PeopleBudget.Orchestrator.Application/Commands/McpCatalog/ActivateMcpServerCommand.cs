using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.McpCatalog;

/// <summary>Habilita um servidor MCP pelo Portal (RIC-62/D3): handshake
/// `tools/list` reconcilia o cadastro de tools e o catalogo `tools` antes de
/// ativar. <paramref name="ActivatedBy"/> = users._id do operador (createdBy das
/// tools novas no catalogo).</summary>
public record ActivateMcpServerCommand(string Id, Guid ActivatedBy) : IRequest<McpServerDto>;
