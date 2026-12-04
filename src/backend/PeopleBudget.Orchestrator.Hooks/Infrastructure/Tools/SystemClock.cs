using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>Relogio real: hora do sistema + espera por Thread.Sleep.</summary>
public sealed class SystemClock : IClock
{
  public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

  public void Sleep(TimeSpan duration)
  {
    if (duration > TimeSpan.Zero) Thread.Sleep(duration);
  }
}
