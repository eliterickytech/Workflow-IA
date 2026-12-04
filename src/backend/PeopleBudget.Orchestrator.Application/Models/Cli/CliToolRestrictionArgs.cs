using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Application.Services.Mcp;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Argumentos que RESTRINGEM as ferramentas de uma sessao de CLI (RIC-229, Fase D).
///
/// <para>Existe por causa de um risco especifico: a sessao Script do modo `Base de
/// dados` gera scripts de <c>update</c>, e a CLI e lancada com auto-aprovacao
/// (<see cref="CliAutoApprovalArgs"/>). Um modelo que acabou de escrever um script fica
/// a um passo de "ja que escrevi, executo" — e com shell liberado ele consegue. A
/// instrucao no prompt nao segura isso; a restricao de ferramenta segura.</para>
///
/// <para><b>Ferramenta que nao sabe restringir devolve <c>null</c>, nao vazio.</b> A
/// diferenca importa: vazio significaria "nao precisa de argumento" e a sessao seguiria
/// destravada. <c>null</c> significa "nao da para garantir aqui", e quem chama deve
/// degradar de forma explicita — rodar sem as tools de banco em vez de rodar sem
/// trava.</para>
/// </summary>
public static class CliToolRestrictionArgs
{
  /// <summary>Nome do servidor MCP da casa no catalogo. O padrao de tool abaixo depende dele:
  /// renomear o servidor sem trocar aqui faz a sessao Script perder o banco EM SILENCIO — o
  /// filtro deixa de casar, nenhuma tool entra, e a conversa segue com uma resposta pior sem
  /// aviso nenhum.</summary>
  public const string OrchestratorServerName = "orchestrator";

  /// <summary>
  /// Padrao das tools de banco como a CLI as enxerga. Sao TRES partes: a entrada do gateway na
  /// config da CLI, o servidor do catalogo que o gateway usa de prefixo, e a tool. Um padrao
  /// sem o prefixo do servidor nao casa com nada, e a CLI nega toda chamada.
  /// </summary>
  public static readonly string ProductDatabaseToolPattern =
    $"mcp__{McpGatewayService.HarnessEntryName}__{OrchestratorServerName}{McpGatewayService.ToolNameSeparator}product_db_*";

  /// <summary>
  /// Ferramentas de leitura que a sessao Script precisa: ler o codigo-fonte, as
  /// memorias e o dicionario. Shell fica de fora de proposito — e por ele que um
  /// `mongosh` local seria alcancado.
  /// </summary>
  private static readonly string[] ReadOnlyToolNames =
    ["Read", "Glob", "Grep", "WebFetch", ProductDatabaseToolPattern];

  /// <summary>
  /// Args de restricao para a ferramenta, ou <c>null</c> quando ela nao oferece o
  /// recurso.
  ///
  /// Hoje so o <c>claude</c> aceita uma allowlist explicita de ferramentas por
  /// invocacao. <c>codex</c>, <c>gemini</c> e <c>copilot</c> expoem apenas modos de
  /// aprovacao globais, que ligam ou desligam tudo — nao servem para "leitura sim,
  /// shell nao".
  /// </summary>
  public static IReadOnlyList<string>? For(string cliTool)
    => (cliTool ?? string.Empty).Trim().ToLowerInvariant() switch
    {
      "claude" => ["--allowedTools", string.Join(",", ReadOnlyToolNames)],
      _ => null
    };

  /// <summary>True quando a ferramenta consegue rodar uma sessao restrita.</summary>
  public static bool Supports(string cliTool) => For(cliTool) is not null;

  /// <summary>Ferramentas que hoje sustentam a sessao Script com tools de banco.</summary>
  public static IReadOnlyList<string> SupportedTools()
    => CliToolCatalog.LlmToolNames.Where(Supports).ToList();
}
