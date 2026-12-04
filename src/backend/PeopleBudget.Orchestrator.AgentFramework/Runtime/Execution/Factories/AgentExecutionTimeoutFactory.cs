using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;

/// <summary>Timeout de step por rota: CLI usa ExecutionRoute.CliTimeoutMinutes;
/// API usa OpenAI.TimeoutMinutes. Ambos com piso de 1 minuto.</summary>
public class AgentExecutionTimeoutFactory : IAgentExecutionTimeoutFactory
{
  private readonly AgentFrameworkOptions _options;

  public AgentExecutionTimeoutFactory(IOptions<AgentFrameworkOptions> options)
  {
    _options = options.Value;
  }

  /// <inheritdoc />
  public int GetTimeoutMinutes(bool isCliRoute)
    => Math.Max(1, isCliRoute ? _options.ExecutionRoute.CliTimeoutMinutes : _options.OpenAI.TimeoutMinutes);

  /// <inheritdoc />
  public CancellationTokenSource Create(bool isCliRoute, CancellationToken cancellationToken)
  {
    var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutCts.CancelAfter(TimeSpan.FromMinutes(GetTimeoutMinutes(isCliRoute)));
    return timeoutCts;
  }
}
