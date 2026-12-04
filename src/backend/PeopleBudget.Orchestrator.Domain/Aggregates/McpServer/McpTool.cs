using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;

public class McpTool : Entity<McpToolId>
{
  public McpServerId McpServerId { get; private set; }
  public string Name { get; private set; }
  public string Description { get; private set; }

  /// <summary>Habilitacao individual da tool: o seed cadastra todas habilitadas e
  /// o usuario pode desmarcar no Portal. Tool desabilitada nao vira AIFunction no
  /// resolve do runtime nem pode ser invocada.</summary>
  public bool IsEnabled { get; private set; }

  internal McpTool(
    McpToolId id,
    McpServerId mcpServerId,
    string name,
    string description,
    bool isEnabled = true)
  {
    Id = id;
    McpServerId = mcpServerId;
    Name = name;
    Description = description;
    IsEnabled = isEnabled;
  }

  internal void SetEnabled(bool enabled) => IsEnabled = enabled;

  internal void UpdateDescription(string description) => Description = description;

  private McpTool() { }
}
