using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

public sealed class DatadogRumClient(IMcpServerRepository servers, IMcpCredentialResolver credentials,
  IMcpTransportClient transport, IMCPClient client) : IDatadogRumClient
{
  public const string SearchTool = "search_datadog_rum_events";
  public const string CountTool = "aggregate_rum_events";
  private static readonly string[] ReadTools = [SearchTool, CountTool];

  public async Task EnsureReadyAsync(Guid userId, Guid projectId, CancellationToken ct)
  {
    var server = await servers.GetByNameAsync("datadog", ct)
      ?? throw new DomainException("MCP Datadog nao cadastrado no multiagente.");
    if (!server.IsActive || server.ProjectId is { } owner && owner != projectId)
      throw new DomainException("MCP Datadog indisponivel neste projeto.");
    if (server.Transport.Equals("stdio", StringComparison.OrdinalIgnoreCase))
      throw new DomainException("A extracao Datadog exige o MCP HTTP cadastrado, com token pessoal no banco.");
    foreach (var tool in ReadTools)
      if (!server.Tools.Any(t => t.Name == tool && t.IsEnabled))
        throw new DomainException($"A tool {tool} nao esta habilitada no MCP Datadog.");
    var resolved = await credentials.ResolveAsync(userId, server, projectId, ct);
    if (resolved.Credential is null || resolved.IsMissing)
      throw new DomainException(resolved.Problem ?? "Cadastre seu token Datadog em Configuracao pessoal > MCPs.");
    var available = await transport.ListToolsAsync(server, resolved.Credential.Token, ct);
    foreach (var tool in ReadTools)
      if (!available.Any(t => t.Name == tool))
        throw new DomainException($"O MCP Datadog nao anunciou {tool}. Confira a conexao e as permissoes do token pessoal.");
  }

  public async Task<JsonElement> CallAsync(Guid userId, Guid projectId, string tool,
    Dictionary<string, object> arguments, CancellationToken ct)
  {
    if (!ReadTools.Contains(tool)) throw new DomainException("A extracao aceita somente as tools de leitura RUM.");
    arguments["telemetry"] = new { intent = "Export portal page views to CSV using the user's registered MCP connection." };
    var result = await client.InvokeToolAsync(tool, arguments, ct, new MCPInvocationContext(
      UserId: new UserId(userId), InvocationSource: "portal-db-script", AllowWrite: false,
      AllowedTools: ReadTools, AllowedServers: ["datadog"], ProjectId: projectId));
    if (!result.Success) throw new DomainException("A chamada MCP Datadog falhou. Confira a conexao e as permissoes do token pessoal.");
    return DatadogRumResponse.Parse(result.Output, tool);
  }
}
