using PeopleBudget.Orchestrator.Application.Models.Mcp;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

/// <summary>
/// Tools do proprio orquestrador atendidas DENTRO da API (RIC-205), sem processo filho.
/// O gateway <c>/mcp</c> e o unico endpoint, e para o servidor proprio ele resolve em
/// processo — some do caminho critico o executavel publicado a mao, que e gitignored e
/// apodrece em silencio (a RIC-180 custou dias por causa disso). Servidores MCP de
/// terceiros seguem pelo pool/transporte normal.
/// </summary>
public interface INativeMcpToolHost
{
  /// <summary>
  /// Marcador que identifica, no <c>command</c> do catalogo, o servidor que E o proprio
  /// orquestrador.
  ///
  /// <para>E um marcador e nao o nome porque o admin pode renomear o servidor na tela de
  /// MCP; e deixou de ser o caminho de um executavel porque o atendimento passou a ser em
  /// processo — amarrar a identidade do servidor proprio a um .exe publicado a mao era o
  /// que fazia a tool sumir quando o binario ficava velho.</para>
  /// </summary>
  const string NativeMarker = "{ORCHESTRATOR_NATIVE}";

  /// <summary>True quando o registro do catalogo carrega o marcador do servidor proprio.</summary>
  /// <param name="serverCommand">Campo <c>command</c> do registro no catalogo.</param>
  /// <returns>True para o servidor do proprio orquestrador.</returns>
  bool Owns(string? serverCommand);

  /// <summary>Tools anunciadas em processo, com schema tipado (nao ha handshake
  /// para descobri-lo: ele e conhecido em tempo de compilacao).</summary>
  IReadOnlyList<NativeMcpTool> Tools { get; }

  /// <summary>Tools que cabem no perfil de capacidades do projeto. E a lista que se ANUNCIA:
  /// uma tool de Jira nao aparece para um projeto cujo tracker e outro.</summary>
  /// <param name="profile">Perfil de capacidades do projeto de quem pede.</param>
  /// <returns>Subconjunto de <see cref="Tools"/> aplicavel ao perfil.</returns>
  IReadOnlyList<NativeMcpTool> ToolsFor(Domain.ValueObjects.UserCapabilityProfile profile);

  /// <summary>Executa a tool em processo. Credencial e a do usuario autenticado
  /// (<c>ICallerJiraTrackerCredentials</c>), nao mais a env injetada no filho.</summary>
  /// <param name="server">Servidor do catalogo pelo qual a chamada chegou. E o que diz a uma tool
  /// de banco por ambiente qual projeto e qual ambiente ler; nulo = servidor proprio.</param>
  Task<MCPToolResult> InvokeAsync(
    string toolName,
    Dictionary<string, object> parameters,
    CancellationToken ct = default,
    Models.Mcp.NativeMcpServerContext? server = null);
}
