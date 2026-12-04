using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Barra skill que mande resolver servidor MCP pelo arquivo de configuracao da IDE
/// (<c>.vscode/mcp.json</c>) em vez do catalogo do orquestrador.
///
/// <para>Tres skills faziam isso e as tres estavam quebradas do mesmo jeito: o
/// <c>.vscode/mcp.json</c> deste repositorio declara apenas <c>drawio</c>, <c>markitdown</c> e
/// <c>microsoft-learn</c>, enquanto elas procuravam <c>sonarqube</c>, <c>azure-devops</c> e
/// <c>jira</c>. A instrucao existia, parecia correta na leitura, e nunca resolveu nada.</para>
///
/// <para>O arquivo da IDE tambem e local da maquina: nao entra no catalogo, nao tem credencial
/// por usuario, nao passa pelo <c>tools/list</c> da ativacao e nao existe no agente headless.
/// A fonte unica e <c>GET /api/mcp/servers</c>.</para>
///
/// <para>A checagem e deliberadamente estreita — so <c>.vscode/mcp.json</c>. Os arquivos
/// <c>&lt;nome&gt;.mcp.json</c> de <c>.ai/_shared/mcp/</c> SAO o catalogo projetado em disco, e
/// cita-los e legitimo; uma regra que casasse "mcp.json" solto bloquearia a documentacao do
/// proprio catalogo.</para>
/// </summary>
public static partial class SkillMcpSourcePolicy
{
  [GeneratedRegex(@"\.vscode[/\\]mcp\.json", RegexOptions.IgnoreCase)]
  private static partial Regex IdeMcpFileRegex();

  /// <summary>Mensagem devolvida ao Portal quando a skill e recusada.</summary>
  public const string Violation =
    "A skill referencia '.vscode/mcp.json'. Servidor MCP se resolve pelo catalogo do "
    + "orquestrador (GET /api/mcp/servers), nunca por arquivo de configuracao de IDE: o arquivo "
    + "e local da maquina, nao tem credencial por usuario, nao passa pelo handshake tools/list e "
    + "nao existe na sessao headless do agente. Cadastre ou ative o servidor em Servidores MCP e "
    + "referencie-o pelo nome.";

  /// <summary>Valida o conteudo da skill. Conteudo vazio ou sem a referencia passa direto.</summary>
  /// <param name="content">Corpo da skill.</param>
  /// <exception cref="DomainException">Quando a skill aponta para o arquivo da IDE.</exception>
  public static void EnsureResolvesMcpFromCatalog(string? content)
  {
    if (string.IsNullOrWhiteSpace(content)) return;
    if (!IdeMcpFileRegex().IsMatch(content)) return;

    throw new DomainException(Violation);
  }
}
