using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;

namespace PeopleBudget.Orchestrator.Application.Models.Mcp;

/// <summary>Identidade de implementacao, independente do nome editavel no catalogo.</summary>
public static class NativeMcpConnector
{
  public static string Command(string key) => INativeMcpToolHost.NativeMarker + ":" + key;

  public static string? Key(string? command)
  {
    var prefix = INativeMcpToolHost.NativeMarker + ":";
    return command?.StartsWith(prefix, StringComparison.Ordinal) == true
      ? command[prefix.Length..].Trim() : null;
  }

  public static bool BelongsTo(NativeMcpTool tool, string? command)
    => string.Equals(tool.ConnectorKey, Key(command), StringComparison.Ordinal);
}
