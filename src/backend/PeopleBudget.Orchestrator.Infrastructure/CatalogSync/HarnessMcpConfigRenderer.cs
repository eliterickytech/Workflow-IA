using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Renderiza a entrada unica de MCP - a ponte <c>ma-hooks mcp-proxy</c> para o gateway
/// <c>/mcp</c> - no formato que cada harness le.
///
/// <para>Cada CLI procura a configuracao de MCP num arquivo e num formato proprios. Gerar so o
/// do VS Code deixava as outras sem as integracoes do Portal: a sessao abria, os hooks rodavam,
/// e nenhuma tool do catalogo aparecia. Aqui mora a lista completa de destinos, para que
/// ativar um servidor no Portal valha igual em todas.</para>
///
/// <para>Nenhum formato carrega credencial: quem autentica e a ponte, lendo o token da sessao
/// pelo mesmo caminho que os hooks usam.</para>
/// </summary>
public static class HarnessMcpConfigRenderer
{
  /// <summary>Nome da unica entrada. Estavel: as CLIs prefixam as tools com ele, e trocar
  /// quebraria toda permissao ou referencia ja gravada com o nome antigo.</summary>
  public const string GatewayName = McpGatewayService.HarnessEntryName;

  /// <summary>Caminho da ponte a partir da raiz do repositorio.</summary>
  public const string ProxyRelativePath = ".ai/hooks/bin/ma-hooks.dll";

  private const string ProxyCommand = "dotnet";
  private const string ProxySubcommand = "mcp-proxy";

  private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

  /// <summary>Destinos renderizados, um por harness.</summary>
  public static IReadOnlyList<HarnessMcpConfigTarget> Targets { get; } =
  [
    new(".vscode/mcp.json", "VS Code (Copilot Chat)", RenderVsCode),
    new(".mcp.json", "Claude Code e Copilot CLI", RenderMcpJson),
    new(".codex/config.toml", "Codex", RenderCodexToml),
    new(".kiro/settings/mcp.json", "Kiro IDE e CLI V3", RenderKiro)
  ];

  /// <summary>
  /// Formato do VS Code: chave <c>servers</c> e caminho por <c>${workspaceFolder}</c>, que o
  /// proprio editor resolve para a pasta aberta.
  /// </summary>
  /// <param name="repoRoot">Raiz do repositorio; nao usada, o editor resolve a pasta.</param>
  /// <param name="gatewayUrl">Endereco do gateway.</param>
  public static string RenderVsCode(string repoRoot, string gatewayUrl)
    => Serialize("servers", ProxyArgs("${workspaceFolder}/" + ProxyRelativePath, gatewayUrl));

  /// <summary>
  /// Formato <c>.mcp.json</c> da raiz: chave <c>mcpServers</c>, lido pelo Claude Code e pelo
  /// Copilot CLI. O caminho da ponte e absoluto porque essas CLIs iniciam o servidor a partir
  /// do diretorio em que a sessao foi aberta, que pode ser uma subpasta.
  /// </summary>
  /// <param name="repoRoot">Raiz do repositorio nesta maquina.</param>
  /// <param name="gatewayUrl">Endereco do gateway.</param>
  public static string RenderMcpJson(string repoRoot, string gatewayUrl)
    => Serialize("mcpServers", ProxyArgs(AbsoluteProxyPath(repoRoot), gatewayUrl));

  /// <summary>
  /// Formato do Codex: tabela <c>mcp_servers</c> no <c>.codex/config.toml</c> do projeto.
  /// </summary>
  /// <param name="repoRoot">Raiz do repositorio nesta maquina.</param>
  /// <param name="gatewayUrl">Endereco do gateway.</param>
  public static string RenderCodexToml(string repoRoot, string gatewayUrl)
  {
    var args = ProxyArgs(AbsoluteProxyPath(repoRoot), gatewayUrl).Select(TomlString);

    return $"[mcp_servers.{GatewayName}]\n"
      + $"command = {TomlString(ProxyCommand)}\n"
      + $"args = [{string.Join(", ", args)}]\n";
  }

  private static string[] ProxyArgs(string proxyPath, string gatewayUrl)
    => [proxyPath, ProxySubcommand, "--url", gatewayUrl];

  /// <summary>Formato Kiro sem credenciais, com somente a ponte autenticada do Portal.</summary>
  public static string RenderKiro(string repoRoot, string gatewayUrl)
    => JsonSerializer.Serialize(new { mcpServers = new Dictionary<string, object>
      { [GatewayName] = new { command = ProxyCommand, args = ProxyArgs(AbsoluteProxyPath(repoRoot), gatewayUrl) } } }, JsonOptions) + "\n";

  private static string AbsoluteProxyPath(string repoRoot)
    => Path.Combine(repoRoot, ProxyRelativePath).Replace('\\', '/');

  private static string Serialize(string rootKey, string[] args)
  {
    var payload = new Dictionary<string, object>
    {
      [rootKey] = new Dictionary<string, object>(StringComparer.Ordinal)
      {
        [GatewayName] = new Dictionary<string, object>
        {
          ["type"] = "stdio",
          ["command"] = ProxyCommand,
          ["args"] = args
        }
      }
    };

    return JsonSerializer.Serialize(payload, JsonOptions) + "\n";
  }

  private static string TomlString(string value)
    => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}

/// <summary>Arquivo de configuracao de MCP de um harness.</summary>
/// <param name="Path">Caminho do arquivo a partir da raiz do repositorio.</param>
/// <param name="Harness">Quem le o arquivo.</param>
/// <param name="Render">Renderizacao a partir da raiz do repositorio e do endereco do gateway.</param>
public sealed record HarnessMcpConfigTarget(string Path, string Harness, Func<string, string, string> Render);
