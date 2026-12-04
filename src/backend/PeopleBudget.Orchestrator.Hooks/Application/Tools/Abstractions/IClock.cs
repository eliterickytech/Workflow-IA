namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>
/// Relogio e espera injetaveis — permitem testar o polling de gate e os
/// calculos de duracao/timeout sem depender do relogio real.
/// </summary>
public interface IClock
{
  DateTimeOffset UtcNow { get; }
  void Sleep(TimeSpan duration);
}
