using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Testa o token do usuario para um MCP (nao persiste): sobe o servidor com o token e
/// pede a lista de tools. Token em branco testa o que ja esta no banco.</summary>
public record TestMyMcpCredentialCommand(
  string UserId,
  string McpServerId,
  TestMcpCredentialRequest Request,
  string? ProjectId = null) : IRequest<TestConnectionResult>;

public class TestMyMcpCredentialCommandHandler : IRequestHandler<TestMyMcpCredentialCommand, TestConnectionResult>
{
  private readonly IMcpServerRepository _servers;
  private readonly IMcpCredentialResolver _credentials;
  private readonly IMcpToolDiscovery _discovery;

  public TestMyMcpCredentialCommandHandler(
    IMcpServerRepository servers, IMcpCredentialResolver credentials, IMcpToolDiscovery discovery)
  {
    _servers = servers;
    _credentials = credentials;
    _discovery = discovery;
  }

  public async Task<TestConnectionResult> Handle(TestMyMcpCredentialCommand command, CancellationToken ct)
  {
    if (!Guid.TryParse(command.UserId, out var userId))
      throw new UserNotFoundException(command.UserId);

    if (!Guid.TryParse(command.McpServerId, out var serverId))
      return new TestConnectionResult(false, "Servidor MCP invalido.");

    var server = await _servers.GetByIdAsync(new McpServerId(serverId), ct);
    if (server is null || !server.IsActive)
      return new TestConnectionResult(false, "Servidor MCP nao encontrado ou desativado.");

    var token = command.Request.ApiToken?.Trim();
    if (string.IsNullOrEmpty(token))
    {
      Guid? projectId = Guid.TryParse(command.ProjectId, out var project) ? project : null;
      var resolution = await _credentials.ResolveAsync(userId, server, projectId, ct);
      if (resolution.Credential is null)
        return new TestConnectionResult(false, resolution.Problem ?? "Nenhum token cadastrado.");

      token = resolution.Credential.Token;
    }

    var tools = await _discovery.DiscoverAsync(server.Name, ct, token);
    return tools.Count > 0
      ? new TestConnectionResult(true, $"Conectado: o servidor respondeu {tools.Count} tool(s).")
      : new TestConnectionResult(false, "O servidor nao respondeu com o token informado. Confira o token e a validade.");
  }
}
