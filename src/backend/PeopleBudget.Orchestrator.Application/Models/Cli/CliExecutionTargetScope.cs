namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Canal efetivo declarado pelo driver, separado do transporte CLI/API.</summary>
public sealed class CliExecutionTargetScope : IDisposable
{
  private static readonly AsyncLocal<CliExecutionTargetScope?> Slot = new();
  private readonly CliExecutionTargetScope? _previous;
  public static CliExecutionTargetScope? Current => Slot.Value;
  public string Channel { get; }
  public CliExecutionTargetScope(string channel)
  {
    if (channel is not ("Local" or "Remote")) throw new ArgumentException("Canal de execucao invalido.", nameof(channel));
    Channel = channel;
    _previous = Slot.Value;
    Slot.Value = this;
  }
  public void Dispose() => Slot.Value = _previous;
}
