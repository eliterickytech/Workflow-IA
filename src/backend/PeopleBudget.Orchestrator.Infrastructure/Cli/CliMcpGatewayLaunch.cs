using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Services.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// MCP da CLI que o orquestrador dispara: o gateway da API, e so ele.
///
/// <para>Cada CLI carrega, alem do projeto, o que estiver na configuracao pessoal de quem a
/// instalou - conectores da conta, plugins, servidores do usuario, os embutidos da propria
/// ferramenta. Numa execucao de workflow isso dava ao agente servidores que o Portal nao
/// conhece. Aqui cada ferramenta recebe a entrada do gateway e a instrucao de ignorar todo o
/// resto, do jeito que ela aceita:</para>
///
/// <list type="bullet">
///   <item><c>claude</c>: <c>--mcp-config</c> com <c>--strict-mcp-config</c>.</item>
///   <item><c>copilot</c>: <c>--additional-mcp-config</c>, sem os embutidos e com os
///   servidores pessoais desligados por nome.</item>
///   <item><c>gemini</c>: arquivo de settings de sistema com a entrada, e a lista de
///   servidores permitidos.</item>
///   <item><c>codex</c>: a tabela <c>mcp_servers</c> inteira substituida por <c>-c</c>.</item>
/// </list>
///
/// <para>A entrada chega por argumento ou ambiente, entao vale em qualquer diretorio de
/// trabalho, inclusive repositorio que nao tem arquivo de configuracao de MCP. Sem a ponte
/// publicada a CLI sobe sem MCP nenhum: nunca com os servidores pessoais.</para>
///
/// <para>Nenhum argumento carrega credencial: quem autentica e a ponte, com o token que vai
/// no ambiente do processo.</para>
/// </summary>
public sealed class CliMcpGatewayLaunch
{
  /// <summary>Variavel que aponta o Gemini para um arquivo de settings de sistema.</summary>
  public const string GeminiSystemSettingsEnvVar = "GEMINI_CLI_SYSTEM_SETTINGS_PATH";

  private const string DefaultApiBaseUrl = "http://localhost:6678";

  private static readonly string[] CopilotBuiltInFlag = ["--disable-builtin-mcps"];

  private static readonly JsonDocumentOptions Lenient = new()
  {
    CommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
  };

  private readonly IRepoRootResolver _repoRoot;
  private readonly IConfiguration _configuration;
  private readonly ILogger<CliMcpGatewayLaunch> _logger;
  private readonly string _copilotUserConfigPath;

  public CliMcpGatewayLaunch(
    IRepoRootResolver repoRoot,
    IConfiguration configuration,
    ILogger<CliMcpGatewayLaunch> logger)
    : this(repoRoot, configuration, logger, DefaultCopilotUserConfigPath())
  {
  }

  /// <summary>Sobrecarga com o caminho da configuracao pessoal do Copilot explicito, para o
  /// teste nao depender da maquina.</summary>
  public CliMcpGatewayLaunch(
    IRepoRootResolver repoRoot,
    IConfiguration configuration,
    ILogger<CliMcpGatewayLaunch> logger,
    string copilotUserConfigPath)
  {
    _repoRoot = repoRoot;
    _configuration = configuration;
    _logger = logger;
    _copilotUserConfigPath = copilotUserConfigPath;
  }

  /// <summary>Argumentos que entregam o gateway e desligam os demais servidores.</summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <returns>Argumentos da CLI; vazio para ferramenta desconhecida.</returns>
  public IReadOnlyList<string> ArgsFor(string cliTool)
  {
    var configPath = GatewayConfigPath();

    return Normalize(cliTool) switch
    {
      "claude" => configPath is null
        ? ["--strict-mcp-config"]
        : ["--mcp-config", configPath, "--strict-mcp-config"],

      "copilot" =>
      [
        .. configPath is null ? Array.Empty<string>() : ["--additional-mcp-config", "@" + configPath],
        .. CopilotBuiltInFlag,
        .. CopilotUserServers().SelectMany(server => new[] { "--disable-mcp-server", server })
      ],

      "kiro" => KiroLaunchProfile.Prepare(configPath),

      "gemini" => ["--allowed-mcp-server-names", McpGatewayService.HarnessEntryName],

      "codex" => ["-c", "mcp_servers=" + CodexServersTable()],

      _ => []
    };
  }

  /// <summary>Variaveis de ambiente que entregam o gateway a ferramenta que nao o aceita por
  /// argumento.</summary>
  /// <param name="cliTool">Ferramenta de linha de comando alvo.</param>
  /// <returns>Variaveis a somar ao ambiente do processo.</returns>
  public IReadOnlyDictionary<string, string> EnvironmentFor(string cliTool)
  {
    var environment = new Dictionary<string, string>(StringComparer.Ordinal);

    if (Normalize(cliTool) == "gemini" && GatewayConfigPath() is { } configPath)
      environment[GeminiSystemSettingsEnvVar] = configPath;

    return environment;
  }

  /// <summary>
  /// Arquivo com a entrada do gateway, no formato <c>mcpServers</c> que Claude Code, Copilot e
  /// Gemini leem. O nome sai do conteudo: chamadas iguais reusam o mesmo arquivo, e ele nao
  /// carrega credencial.
  /// </summary>
  /// <returns>Caminho do arquivo, ou nulo quando a ponte nao esta publicada.</returns>
  public string? GatewayConfigPath()
  {
    var repoRoot = RepoRootWithProxy();
    if (repoRoot is null)
      return null;

    return EnsureConfigFile(repoRoot, GatewayUrl());
  }

  /// <summary>Grava, se ainda nao existe, o arquivo com a entrada do gateway.</summary>
  /// <param name="repoRoot">Raiz do repositorio, onde a ponte esta publicada.</param>
  /// <param name="gatewayUrl">URL do endpoint <c>/mcp</c>.</param>
  /// <returns>Caminho do arquivo.</returns>
  public static string EnsureConfigFile(string repoRoot, string gatewayUrl)
  {
    var json = HarnessMcpConfigRenderer.RenderMcpJson(repoRoot, gatewayUrl);
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16].ToLowerInvariant();
    var path = Path.Combine(Path.GetTempPath(), $"orchestrator-mcp-{hash}.json");

    if (!File.Exists(path))
      File.WriteAllText(path, json);

    return path;
  }

  /// <summary>Endpoint do gateway. A base sai da configuracao para o cenario hospedado, em que
  /// a API nao esta em localhost.</summary>
  /// <returns>URL absoluta do <c>/mcp</c>.</returns>
  public string GatewayUrl()
  {
    var configured = _configuration["Cli:ApiBaseUrl"];
    var baseUrl = string.IsNullOrWhiteSpace(configured) ? DefaultApiBaseUrl : configured.Trim();

    return $"{baseUrl.TrimEnd('/')}/mcp";
  }

  /// <summary>
  /// Raiz do repositorio quando a ponte esta publicada nela. Sem a ponte a sessao sobe sem MCP,
  /// entao a falta e registrada em log.
  /// </summary>
  /// <returns>Raiz do repositorio, ou nulo.</returns>
  public string? RepoRootWithProxy()
  {
    var repoRoot = _repoRoot.Resolve();

    if (string.IsNullOrWhiteSpace(repoRoot))
    {
      _logger.LogWarning("CLI sem MCP: a raiz do repositorio nao foi resolvida.");
      return null;
    }

    var proxyPath = Path.Combine(repoRoot, HarnessMcpConfigRenderer.ProxyRelativePath);
    if (File.Exists(proxyPath))
      return repoRoot;

    _logger.LogWarning("CLI sem MCP: a ponte nao esta publicada em {ProxyPath}.", proxyPath);
    return null;
  }

  /// <summary>Tabela <c>mcp_servers</c> do Codex so com o gateway; vazia sem a ponte.</summary>
  private string CodexServersTable()
  {
    var repoRoot = RepoRootWithProxy();
    if (repoRoot is null)
      return "{}";

    var proxyPath = Path.Combine(repoRoot, HarnessMcpConfigRenderer.ProxyRelativePath).Replace('\\', '/');
    var args = new[] { proxyPath, "mcp-proxy", "--url", GatewayUrl() }.Select(TomlString);

    return $"{{{McpGatewayService.HarnessEntryName}={{command=\"dotnet\",args=[{string.Join(",", args)}]}}}}";
  }

  /// <summary>Servidores da configuracao pessoal do Copilot, para desligar por nome.</summary>
  private IReadOnlyList<string> CopilotUserServers()
  {
    try
    {
      if (!File.Exists(_copilotUserConfigPath))
        return [];

      using var document = JsonDocument.Parse(File.ReadAllText(_copilotUserConfigPath), Lenient);
      if (document.RootElement.ValueKind != JsonValueKind.Object
          || !document.RootElement.TryGetProperty("mcpServers", out var servers)
          || servers.ValueKind != JsonValueKind.Object)
        return [];

      return servers.EnumerateObject()
        .Select(server => server.Name)
        .Where(name => !string.Equals(name, McpGatewayService.HarnessEntryName, StringComparison.OrdinalIgnoreCase))
        .ToList();
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
    {
      _logger.LogWarning(exception, "Configuracao pessoal de MCP do Copilot ilegivel em {Path}.", _copilotUserConfigPath);
      return [];
    }
  }

  private static string DefaultCopilotUserConfigPath()
    => Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".copilot", "mcp-config.json");

  private static string Normalize(string cliTool) => (cliTool ?? string.Empty).Trim().ToLowerInvariant();

  private static string TomlString(string value)
    => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
