namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;

/// <summary>
/// Fabrica do CTS de timeout de execucao de step, com limite por rota: a rota
/// CLI usa ExecutionRoute.CliTimeoutMinutes (steps de agente completos, longos)
/// e a rota API usa OpenAI.TimeoutMinutes.
/// </summary>
public interface IAgentExecutionTimeoutFactory
{
  /// <summary>Cria um CTS encadeado ao token de entrada com o timeout da rota.</summary>
  CancellationTokenSource Create(bool isCliRoute, CancellationToken cancellationToken);

  /// <summary>Timeout efetivo (minutos, minimo 1) para a rota informada.</summary>
  int GetTimeoutMinutes(bool isCliRoute);
}
