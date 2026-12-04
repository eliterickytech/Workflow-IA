using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Sessao SCRIPT do modo `Base de dados`: as tools de banco do orquestrador mais a trava que
/// impede a sessao de executar o que ela mesma gerou.
///
/// <para><b>Os dois andam juntos, sempre.</b> Dar tools de banco a uma sessao que gera script de
/// <c>update</c> sem restringir o shell seria pior que nao dar nada: o modelo ganharia contexto
/// para escrever o script E o meio de executa-lo. Por isso <see cref="LaunchFor"/> devolve
/// <c>null</c> - e nao um resultado parcial - quando a ferramenta nao sabe restringir. Quem
/// chama degrada para a sessao sem tools.</para>
///
/// <para><b>MCP entra do mesmo jeito que no harness.</b> A config aponta para a ponte
/// <c>ma-hooks mcp-proxy</c>, e o token vai no AMBIENTE do processo
/// (<c>PEOPLEBUDGET_TOKEN</c>), que a ponte le a cada requisicao. O arquivo de config nao
/// carrega credencial: o cabecalho <c>Authorization</c> escrito nele deixava o token legivel
/// na pasta temporaria.</para>
///
/// <para>As dependencias sao resolvidas por ESCOPO a cada chamada, e nao injetadas no
/// construtor: o <c>CliSessionManager</c> que consome esta classe e singleton, e guardar
/// <c>ICurrentUserService</c> nele prenderia o primeiro usuario que abrisse uma sessao para
/// todos os seguintes.</para>
/// </summary>
public sealed class CliScriptSessionLaunch
{
  private const string DefaultApiBaseUrl = "http://localhost:6678";

  /// <summary>Papel do token da sessao de script. Nao concede nada por si: o RBAC do gateway
  /// decide o que cada tool pode ler.</summary>
  private const string SessionRole = "ScriptSession";

  private readonly IServiceScopeFactory _scopeFactory;
  private readonly IConfiguration _configuration;

  public CliScriptSessionLaunch(IServiceScopeFactory scopeFactory, IConfiguration configuration)
  {
    _scopeFactory = scopeFactory;
    _configuration = configuration;
  }

  /// <summary>
  /// Argumentos e ambiente da sessao restrita, ou <c>null</c> quando ela nao pode ser garantida.
  /// </summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <returns>Config de MCP, trava e token; ou <c>null</c> para degradar sem tools.</returns>
  public CliScriptSession? LaunchFor(string cliTool)
  {
    var restriction = CliToolRestrictionArgs.For(cliTool);
    if (restriction is null)
      return null;

    using var scope = _scopeFactory.CreateScope();

    var token = IssueSessionToken(scope.ServiceProvider);
    if (token is null)
      return null;

    var repoRoot = ResolveRepoRootWithProxy(scope.ServiceProvider);
    if (repoRoot is null)
      return null;

    var configPath = CliMcpGatewayLaunch.EnsureConfigFile(repoRoot, ResolveGatewayUrl());

    return new CliScriptSession(
      ["--mcp-config", configPath, "--strict-mcp-config", .. restriction],
      new Dictionary<string, string>(StringComparer.Ordinal) { [UserSessionFile.TokenKey] = token });
  }

  /// <summary>True quando a ferramenta sustenta a sessao restrita com tools de banco.</summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <returns>True quando ha restricao conhecida, dono para emitir o token e a ponte publicada.</returns>
  public bool Supports(string cliTool)
  {
    if (!CliToolRestrictionArgs.Supports(cliTool))
      return false;

    using var scope = _scopeFactory.CreateScope();

    return IssueSessionToken(scope.ServiceProvider) is not null
      && ResolveRepoRootWithProxy(scope.ServiceProvider) is not null;
  }

  /// <summary>
  /// Config MCP com um servidor so: a ponte para o gateway do proprio orquestrador. E o mesmo
  /// formato que a Sincronizacao do Ambiente grava no <c>.mcp.json</c> do harness. Puro/testavel.
  /// </summary>
  /// <param name="repoRoot">Raiz do repositorio, onde a ponte esta publicada.</param>
  /// <param name="gatewayUrl">URL do endpoint <c>/mcp</c>.</param>
  /// <returns>JSON no formato que as CLIs esperam em <c>--mcp-config</c>, sem credencial.</returns>
  public static string BuildMcpConfigJson(string repoRoot, string gatewayUrl)
    => HarnessMcpConfigRenderer.RenderMcpJson(repoRoot, gatewayUrl);

  /// <summary>Endpoint do gateway. A base sai da configuracao para o cenario hospedado, em que
  /// a API nao esta em localhost.</summary>
  /// <returns>URL absoluta do <c>/mcp</c>.</returns>
  private string ResolveGatewayUrl()
  {
    var configured = _configuration["Cli:ApiBaseUrl"];
    var baseUrl = string.IsNullOrWhiteSpace(configured) ? DefaultApiBaseUrl : configured.Trim();

    return $"{baseUrl.TrimEnd('/')}/mcp";
  }

  /// <summary>
  /// Raiz do repositorio quando a ponte esta publicada nela. Sem a ponte a sessao perderia as
  /// tools sem aviso, entao a falta e registrada em log antes de degradar.
  /// </summary>
  /// <param name="provider">Escopo de servicos da chamada.</param>
  /// <returns>Raiz do repositorio, ou <c>null</c> para degradar sem tools.</returns>
  private static string? ResolveRepoRootWithProxy(IServiceProvider provider)
  {
    var repoRoot = provider.GetService<IRepoRootResolver>()?.Resolve();
    var logger = provider.GetService<ILogger<CliScriptSessionLaunch>>();

    if (string.IsNullOrWhiteSpace(repoRoot))
    {
      logger?.LogWarning("Sessao Base de dados sem tools: a raiz do repositorio nao foi resolvida.");
      return null;
    }

    var proxyPath = Path.Combine(repoRoot, HarnessMcpConfigRenderer.ProxyRelativePath);
    if (File.Exists(proxyPath))
      return repoRoot;

    logger?.LogWarning(
      "Sessao Base de dados sem tools: a ponte de MCP nao esta publicada em {ProxyPath}.",
      proxyPath);
    return null;
  }

  /// <summary>
  /// Emite o token da sessao para o dono do contexto - o usuario da requisicao quando ha uma,
  /// senao o escopo ambiente que o worker publica. Devolve null quando nao ha dono, ou quando o
  /// host nao consegue emitir token.
  /// </summary>
  /// <param name="provider">Escopo de servicos da chamada.</param>
  /// <returns>JWT para o ambiente da sessao, ou null para degradar sem tools.</returns>
  private static string? IssueSessionToken(IServiceProvider provider)
  {
    try
    {
      var currentUser = provider.GetRequiredService<ICurrentUserService>();
      var sessionUser = provider.GetRequiredService<ICliSessionUserResolver>();

      if ((currentUser.UserId ?? sessionUser.Resolve()) is not { } ownerId)
        return null;

      var email = currentUser.Email ?? string.Empty;

      return provider.GetRequiredService<IJwtTokenService>().GenerateToken(
        ownerId.ToString("D"),
        email,
        string.IsNullOrWhiteSpace(email) ? ownerId.ToString("D") : email,
        SessionRole,
        currentUser.ActiveProjectId?.ToString("D"));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      return null;
    }
  }
}

/// <summary>Como lancar a sessao restrita do modo `Base de dados`.</summary>
/// <param name="Args">Argumentos da CLI: config de MCP e trava de ferramentas.</param>
/// <param name="Environment">Variaveis do processo; carregam o token que a ponte de MCP le.</param>
public sealed record CliScriptSession(
  IReadOnlyList<string> Args,
  IReadOnlyDictionary<string, string> Environment);
