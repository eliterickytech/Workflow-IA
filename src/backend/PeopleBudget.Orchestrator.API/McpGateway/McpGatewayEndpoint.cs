using System.Security.Claims;
using ModelContextProtocol.Protocol;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Web.Authorization;

namespace PeopleBudget.Orchestrator.API.McpGateway;

/// <summary>
/// Gateway MCP da API: o endereco unico (<c>/mcp</c>) por onde TODO harness recebe as tools dos
/// servidores ativos no catalogo, anunciadas como <c>{servidor}__{tool}</c>.
///
/// <para>E a porta do harness, e so dele. O cadastro de servidores que o Portal edita fica no
/// REST <c>/api/mcp/servers</c>; o workflow nao passa por aqui, chama o mesmo motor em
/// processo.</para>
///
/// <para>O endpoint so traduz protocolo: quem decide o que anunciar e como executar e o
/// <see cref="IMcpGatewayService"/>. Exige o JWT do login
/// (<see cref="McpGatewayAuthorization"/>), que a ponte <c>ma-hooks mcp-proxy</c> anexa.</para>
/// </summary>
public static class McpGatewayEndpoint
{
  /// <summary>Caminho do gateway na API.</summary>
  public const string Path = "/mcp";

  /// <summary>Registra o servidor MCP da API e os handlers de listagem e de chamada.</summary>
  /// <param name="services">Servicos do host.</param>
  public static IServiceCollection AddMcpGateway(this IServiceCollection services)
  {
    services
      .AddMcpServer(mcpOptions => mcpOptions.ServerInfo = new()
      {
        Name = "orchestrator-gateway",
        Version = "1.0.0"
      })
      .WithHttpTransport()
      .WithListToolsHandler(async (request, cancellationToken) =>
      {
        await using var scope = request.Services!.CreateAsyncScope();
        var gateway = scope.ServiceProvider
          .GetRequiredService<IMcpGatewayService>();
        var tools = await gateway.ListToolsAsync(cancellationToken);

        return new ListToolsResult
        {
          Tools = tools.Select(tool => new Tool
          {
            Name = tool.Name,
            Description = tool.Description,
            InputSchema = McpGatewaySchemaParser.Parse(tool.InputSchemaJson)
          }).ToList()
        };
      })
      .WithCallToolHandler(async (request, cancellationToken) =>
      {
        await using var scope = request.Services!.CreateAsyncScope();
        var gateway = scope.ServiceProvider
          .GetRequiredService<IMcpGatewayService>();
        var principal = scope.ServiceProvider
          .GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
        Guid? userId = Guid.TryParse(
          principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value,
          out var parsedUserId) ? parsedUserId : null;
        var arguments = request.Params?.Arguments?
          .ToDictionary(pair => pair.Key, pair => (object)pair.Value)
          ?? new Dictionary<string, object>();

        var result = await gateway.InvokeAsync(
          request.Params?.Name ?? string.Empty, arguments, userId, cancellationToken);

        return new CallToolResult
        {
          IsError = !result.Success,
          Content =
          [
            new TextContentBlock
            {
              Text = result.Success
                ? result.Output
                : result.Error ?? "Falha ao executar a tool no gateway MCP."
            }
          ]
        };
      });

    return services;
  }

  /// <summary>Publica o gateway em <see cref="Path"/>, exigindo o JWT do login.</summary>
  /// <param name="app">Aplicacao do host.</param>
  public static IEndpointConventionBuilder MapMcpGateway(this WebApplication app)
    => app.MapMcp(Path).RequireAuthorization(McpGatewayAuthorization.PolicyName);
}
