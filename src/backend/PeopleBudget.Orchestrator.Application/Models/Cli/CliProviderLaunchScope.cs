namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Configuracao efemera por chamada; nenhum segredo e persistido ou colocado em argv.</summary>
public sealed class CliProviderLaunchScope : IDisposable
{
  private static readonly AsyncLocal<CliProviderLaunchScope?> Slot = new();
  private readonly CliProviderLaunchScope? _previous;
  public static CliProviderLaunchScope? Current => Slot.Value;
  public string Tool { get; }
  public string SessionTag { get; }
  public string? ApiKey { get; }
  public CliAgentResources? Resources { get; }
  public CliPreparedContext? PreparedContext { get; private set; }

  public void SetPreparedContext(CliPreparedContext context) => PreparedContext = context;

  public CliProviderLaunchScope(string tool, string sessionTag, string? apiKey, CliAgentResources? resources = null)
  {
    Tool = tool;
    SessionTag = sessionTag;
    ApiKey = apiKey;
    Resources = resources;
    _previous = Slot.Value;
    Slot.Value = this;
  }

  public void Dispose() => Slot.Value = _previous;
}
