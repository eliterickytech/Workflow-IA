using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Application.Services.Tools;

/// <summary>
/// "Quem esta invocando" cada tool, tirado da auditoria do gateway MCP. A cada tool executada o
/// gateway grava <c>mcp tool call</c> com <c>details.tool</c> = <c>{servidor}__{tool}</c>,
/// <c>details.server</c> e <c>details.success</c>, no nome do usuario dono da sessao.
///
/// <para>Casa pelo mesmo criterio do <see cref="ToolUsageResolver"/>: o nome exato ou a familia
/// (<c>orchestrator_db_read</c> cobre <c>orchestrator_db_read_find</c>). Quando a tool tem servidor
/// resolvido, chamadas de outro servidor com o mesmo nome nao entram.</para>
/// </summary>
public static class ToolInvocationResolver
{
  /// <summary>Separador do nome anunciado pelo gateway: <c>{servidor}__{tool}</c>.</summary>
  public const string GatewaySeparator = "__";

  /// <summary>Regex de <c>details.tool</c> para a consulta: o trecho depois do servidor e o nome
  /// da tool ou um membro da familia.</summary>
  public static string DetailPattern(string toolName)
    => $"{Regex.Escape(GatewaySeparator)}{Regex.Escape(toolName.Trim())}(_.*)?$";

  /// <summary>A chamada auditada (<c>{servidor}__{tool}</c>) e desta tool.</summary>
  public static bool Matches(string? gatewayToolName, string? callServer, string toolName, string? serverName)
  {
    if (string.IsNullOrWhiteSpace(gatewayToolName) || string.IsNullOrWhiteSpace(toolName))
      return false;

    var name = toolName.Trim();
    var raw = gatewayToolName.Trim();
    var cut = raw.IndexOf(GatewaySeparator, StringComparison.Ordinal);
    var server = cut > 0 ? raw[..cut] : callServer;
    var called = cut >= 0 ? raw[(cut + GatewaySeparator.Length)..] : raw;

    var sameTool = string.Equals(called, name, StringComparison.OrdinalIgnoreCase)
                   || called.StartsWith(name + "_", StringComparison.OrdinalIgnoreCase);
    if (!sameTool)
      return false;

    return string.IsNullOrWhiteSpace(serverName)
           || string.IsNullOrWhiteSpace(server)
           || string.Equals(server, serverName, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>Agrupa as chamadas da tool por usuario: total, falhas, ultima chamada e as tools do
  /// gateway chamadas. Mais chamadas primeiro; empate, a mais recente.</summary>
  public static IReadOnlyList<ToolInvokerDto> Summarize(
    IEnumerable<AuditLog> calls,
    string toolName,
    string? serverName)
  {
    return calls
      .Where(c => Matches(Detail(c, "tool"), Detail(c, "server"), toolName, serverName))
      .GroupBy(c => string.IsNullOrWhiteSpace(c.ActorUserId) ? c.ActorEmail : c.ActorUserId, StringComparer.OrdinalIgnoreCase)
      .Select(g => new ToolInvokerDto(
        g.First().ActorUserId,
        g.OrderByDescending(c => c.Timestamp).First().ActorEmail,
        g.Count(),
        g.Count(IsFailure),
        g.Max(c => c.Timestamp),
        g.Select(c => Detail(c, "tool") ?? string.Empty)
          .Where(t => t.Length > 0)
          .Distinct(StringComparer.OrdinalIgnoreCase)
          .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
          .ToList()))
      .OrderByDescending(i => i.Calls)
      .ThenByDescending(i => i.LastCallAt)
      .ToList();
  }

  private static bool IsFailure(AuditLog call)
    => string.Equals(Detail(call, "success"), "false", StringComparison.OrdinalIgnoreCase);

  private static string? Detail(AuditLog call, string key)
    => call.Details is not null && call.Details.TryGetValue(key, out var value) ? value : null;
}
