namespace PeopleBudget.Orchestrator.Domain.Catalogs;

/// <summary>
/// Definicao de uma ferramenta de linha de comando conhecida pelo orquestrador.
/// </summary>
/// <param name="ToolName">Chave canonica da ferramenta, minuscula (ex.: <c>copilot</c>).</param>
/// <param name="ProviderAliases">Nomes de provider LLM que mapeiam para esta ferramenta
/// (ex.: <c>anthropic</c> -&gt; <c>claude</c>). Vazio para ferramentas de ambiente.</param>
/// <param name="WindowsBinaries">Nomes de arquivo ACEITOS no Windows, em ordem de
/// preferencia. Para as CLIs de LLM a lista e FECHADA: qualquer outro nome (notadamente
/// os <c>.bat</c> embarcados por IDEs) e recusado.</param>
/// <param name="IsLlm">True quando a ferramenta e a CLI de um provider de LLM — nesse caso
/// o caminho vive em <c>users.projects[].llmProviders[].resolvedPath</c>, nao em
/// <c>users.resolvedToolPaths</c>.</param>
public sealed record CliToolDefinition(
  string ToolName,
  IReadOnlyList<string> ProviderAliases,
  IReadOnlyList<string> WindowsBinaries,
  bool IsLlm);

/// <summary>
/// Catalogo UNICO das ferramentas de CLI do orquestrador — a unica fonte de verdade sobre
/// (a) quais binarios sao aceitaveis por ferramenta e (b) qual provider de LLM mapeia para
/// qual CLI.
///
/// <para><b>Por que a lista de binarios e fechada para as CLIs de LLM.</b> No Windows varios
/// produtos instalam homonimos da mesma CLI em diretorios diferentes — a extensao do Copilot
/// para VS Code, por exemplo, publica um <c>copilot.bat</c> proprio dentro do
/// <c>globalStorage</c>. Ele nao atende ao contrato headless que o orquestrador usa, mas
/// vencia a resolucao sempre que o diretorio dele aparecia antes no PATH. Aceitar apenas o
/// nome oficial de cada CLI elimina a ambiguidade na origem.</para>
///
/// <para>Ferramentas de ambiente (node/dotnet/git) nao tem lista fechada: caem nas extensoes
/// lancaveis genericas do Windows.</para>
/// </summary>
public static class CliToolCatalog
{
  /// <summary>CLI do Anthropic Claude. Distribuida como executavel nativo.</summary>
  public static readonly CliToolDefinition Claude =
    new("claude", ["anthropic", "claude"], ["claude.exe"], IsLlm: true);

  /// <summary>CLI do OpenAI Codex. Shim npm.</summary>
  public static readonly CliToolDefinition Codex =
    new("codex", ["openai", "codex"], ["codex.cmd"], IsLlm: true);

  /// <summary>CLI do Google Gemini. Pode vir como executavel nativo ou shim npm.</summary>
  public static readonly CliToolDefinition Gemini =
    new("gemini", ["google", "gemini"], ["gemini.exe", "gemini.cmd"], IsLlm: true);

  /// <summary>CLI do GitHub Copilot. Shim npm — NUNCA o <c>copilot.bat</c> do VS Code.</summary>
  public static readonly CliToolDefinition Copilot =
    new("copilot", ["github", "copilot"], ["copilot.cmd"], IsLlm: true);

  /// <summary>CLI nativa Kiro V3; a chave do catalogo difere do nome do executavel.</summary>
  public static readonly CliToolDefinition Kiro =
    new("kiro", ["kiro", "kiro-cli"], ["kiro-cli.exe"], IsLlm: true);

  /// <summary>CLIs de LLM suportadas pelo orquestrador.</summary>
  public static readonly IReadOnlyList<CliToolDefinition> LlmTools = [Claude, Codex, Gemini, Copilot, Kiro];

  /// <summary>Nomes das CLIs de LLM, para filtros por chave.</summary>
  public static readonly IReadOnlyList<string> LlmToolNames =
    LlmTools.Select(tool => tool.ToolName).ToList();

  /// <summary>Extensoes lancaveis por <c>CreateProcess</c> no Windows, em ordem de
  /// preferencia, para ferramentas SEM lista fechada. O script homonimo sem extensao fica
  /// de fora: ele nao e lancavel e derruba o spawn com Win32 193.</summary>
  private static readonly string[] GenericWindowsExtensions = [".exe", ".cmd", ".bat"];

  /// <summary>Resolve a definicao pela chave da ferramenta. Null para ferramentas de
  /// ambiente e para chaves desconhecidas.</summary>
  public static CliToolDefinition? ByToolName(string? toolName) =>
    string.IsNullOrWhiteSpace(toolName)
      ? null
      : LlmTools.FirstOrDefault(tool =>
          tool.ToolName.Equals(toolName.Trim(), StringComparison.OrdinalIgnoreCase));

  /// <summary>Resolve a definicao pelo nome do provider de LLM (ex.: <c>anthropic</c>).</summary>
  public static CliToolDefinition? ByProviderName(string? providerName) =>
    string.IsNullOrWhiteSpace(providerName)
      ? null
      : LlmTools.FirstOrDefault(tool => tool.ProviderAliases.Contains(
          providerName.Trim(), StringComparer.OrdinalIgnoreCase));

  /// <summary>True quando a chave identifica uma CLI de LLM suportada.</summary>
  public static bool IsLlmTool(string? toolName) => ByToolName(toolName) is not null;

  /// <summary>
  /// Nomes de arquivo a procurar para a ferramenta, em ordem de preferencia. Fora do Windows
  /// e sempre o nome cru. No Windows: a lista fechada da CLI de LLM, ou o nome combinado com
  /// as extensoes genericas. Quando a chave ja vem com extensao, respeita-se como veio.
  /// </summary>
  public static IReadOnlyList<string> BinaryCandidates(string toolName)
  {
    var tool = (toolName ?? string.Empty).Trim();
    if (tool.Length == 0) return [];
    if (!OperatingSystem.IsWindows()) return [tool == "kiro" ? "kiro-cli" : tool];
    if (Path.HasExtension(tool)) return [tool];

    return ByToolName(tool) is { } known
      ? known.WindowsBinaries
      : GenericWindowsExtensions.Select(extension => tool + extension).ToList();
  }

  /// <summary>
  /// True quando <paramref name="path"/> aponta para um binario aceitavel para a ferramenta.
  /// Usado para validar o que o usuario digita na tela de Ambiente e para descartar caminhos
  /// legados ja gravados. Fora do Windows nao ha lista fechada: qualquer caminho passa.
  /// </summary>
  public static bool IsAllowedBinary(string toolName, string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;
    if (!OperatingSystem.IsWindows()) return true;
    if (ByToolName(toolName) is not { } known) return true;

    var fileName = Path.GetFileName(path.Trim());
    return known.WindowsBinaries.Contains(fileName, StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>Lista legivel dos binarios aceitos, para mensagens de erro
  /// (ex.: <c>"gemini.exe" ou "gemini.cmd"</c>).</summary>
  public static string DescribeAllowedBinaries(string toolName) =>
    ByToolName(toolName) is { } known
      ? string.Join(" ou ", known.WindowsBinaries.Select(binary => $"'{binary}'"))
      : string.Empty;
}
