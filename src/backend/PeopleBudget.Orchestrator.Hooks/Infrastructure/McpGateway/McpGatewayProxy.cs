using System.Net.Http.Headers;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

/// <summary>
/// Ponte stdio -> gateway <c>/mcp</c> da API, autenticada com o Bearer da sessao do usuario
/// (RIC-275, item 5.3). E a entrada unica de MCP de todo harness: o arquivo de configuracao de
/// cada CLI chama <c>dotnet .ai/hooks/bin/ma-hooks.dll mcp-proxy</c>.
///
/// <para>Por que uma ponte e nao a URL direto no arquivo: o gateway passou a exigir o mesmo JWT
/// que o resto da API recebe, e o arquivo nao pode carregar o token em claro (a RIC-260 tirou
/// credencial legivel do disco). A ponte le o token do mesmo lugar que os hooks usam para falar
/// com a API (<c>LoadBearer</c>: ambiente injetado pelo Portal, senao a sessao do usuario
/// logado) e o anexa a cada requisicao. Relido por chamada, o login renovado no Portal vale sem
/// reiniciar o harness.</para>
/// </summary>
public static class McpGatewayProxy
{
  private const string GatewayPath = "/mcp";
  private const string ProxyVersion = "1.1.0";

  /// <summary>Roda a ponte ate o harness fechar o stdin.</summary>
  /// <param name="args">Opcional: <c>--url &lt;endereco do /mcp&gt;</c>.</param>
  /// <param name="loadBearer">Leitura do Bearer da sessao; nulo quando nao ha sessao valida.</param>
  public static async Task<int> RunAsync(IReadOnlyList<string> args, Func<string?> loadBearer)
  {
    var gatewayUrl = ResolveUrl(args);
    await Console.Error.WriteLineAsync($"[mcp-proxy] peoplebudget v{ProxyVersion}: ponte iniciada; "
      + "aguardando inicializacao MCP do cliente. O catalogo sera verificado automaticamente.");
    using var http = new HttpClient(new BearerFromSessionHandler(loadBearer) { InnerHandler = new HttpClientHandler() });

    async Task<McpClient> Connect(CancellationToken ct) => await McpClient.CreateAsync(
      new HttpClientTransport(
        new HttpClientTransportOptions { Name = "peoplebudget-gateway", Endpoint = new Uri(gatewayUrl) },
        http),
      new McpClientOptions { InitializationTimeout = GatewayAvailability.RequestTimeout },
      cancellationToken: ct);

    await using (var gateway = new ReconnectingGatewayClient<McpClient>(Connect))
    {
      McpServer? server = null;
      var catalog = new GatewayCatalogMonitor(
        async (parameters, ct) =>
        {
          using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
          timeout.CancelAfter(GatewayAvailability.RequestTimeout);
          return await gateway.SendAsync(
            (client, token) => client.SendRequestAsync<ListToolsRequestParams, ListToolsResult>(
              RequestMethods.ToolsList, parameters ?? new ListToolsRequestParams(), cancellationToken: token).AsTask(), timeout.Token);
        },
        ct => server!.SendNotificationAsync(NotificationMethods.ToolListChangedNotification, ct),
        message => Console.Error.WriteLine(message));
      var options = new McpServerOptions
      {
        ServerInfo = new Implementation { Name = "peoplebudget", Version = ProxyVersion },
        Capabilities = new ServerCapabilities { Tools = new ToolsCapability { ListChanged = true } },
        Handlers = new McpServerHandlers
        {
          ListToolsHandler = async (request, ct) => await catalog.ReadAsync(announce: false, ct, request.Params),
          CallToolHandler = async (request, ct) =>
          {
            try
            {
              return await gateway.SendAsync(
                (client, token) => client.SendRequestAsync<CallToolRequestParams, CallToolResult>(
                  RequestMethods.ToolsCall, request.Params!, cancellationToken: token).AsTask(),
                ct);
            }
            catch (Exception exception) when (GatewayAvailability.IsRecoverable(exception) && !ct.IsCancellationRequested)
            {
              var message = GatewayAvailability.Describe(exception);
              await Console.Error.WriteLineAsync("[mcp-proxy] " + message);
              return new CallToolResult
              {
                IsError = true,
                Content = [new TextContentBlock { Text = message }],
              };
            }
          },
        },
      };

      await using var runningServer = McpServer.Create(new StdioServerTransport("peoplebudget"), options);
      server = runningServer;
      using var stop = new CancellationTokenSource();
      var watcher = WatchCatalogAsync(server, catalog, stop.Token);
      try
      {
        await server.RunAsync();
      }
      finally
      {
        stop.Cancel();
        try { await watcher; } catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
      }
    }

    return 0;
  }

  /// <summary>Espera a inicializacao MCP antes de enviar notificacoes e monitora ate a CLI fechar.</summary>
  private static async Task WatchCatalogAsync(McpServer server, GatewayCatalogMonitor catalog, CancellationToken ct)
  {
    while (server.ClientCapabilities is null)
      await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
    await catalog.RunAsync(GatewayAvailability.RetryInterval, ct);
  }

  /// <summary>
  /// URL do gateway: <c>--url</c>, senao a variavel <c>PEOPLEBUDGET_MCP_URL</c>, senao a base
  /// da API que os hooks ja usam.
  ///
  /// <para>O ultimo passo existe para a entrada versionada (a do Gemini), que nao carrega
  /// <c>--url</c>: ela precisa valer em qualquer ambiente, e a base da API dos hooks ja muda
  /// com ele. Um endereco fixo aqui apontaria a ponte para a maquina local mesmo em servidor.</para>
  /// </summary>
  /// <param name="args">Argumentos do subcomando.</param>
  /// <param name="apiBaseUrl">Base da API; nulo usa a configuracao dos hooks.</param>
  public static string ResolveUrl(IReadOnlyList<string> args, Func<string>? apiBaseUrl = null)
  {
    for (var i = 0; i < args.Count - 1; i++)
    {
      if (args[i] == "--url" && !string.IsNullOrWhiteSpace(args[i + 1]))
        return args[i + 1];
    }

    var fromEnvironment = Environment.GetEnvironmentVariable("PEOPLEBUDGET_MCP_URL");
    if (!string.IsNullOrWhiteSpace(fromEnvironment))
      return fromEnvironment;

    var baseUrl = (apiBaseUrl ?? HookEnvironment.ApiBaseUrl)();
    return baseUrl.TrimEnd('/') + GatewayPath;
  }

  /// <summary>
  /// Anexa o Bearer da sessao a cada requisicao ao gateway. Sem sessao valida a requisicao sai
  /// sem cabecalho e o gateway responde 401, que o harness mostra; inventar credencial aqui nao e
  /// opcao.
  /// </summary>
  /// <param name="loadBearer">Leitura do Bearer da sessao.</param>
  public sealed class BearerFromSessionHandler(Func<string?> loadBearer) : DelegatingHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      var token = loadBearer();
      if (!string.IsNullOrWhiteSpace(token))
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
      return base.SendAsync(request, cancellationToken);
    }
  }
}
