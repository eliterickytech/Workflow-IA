using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Worker;

/// <summary>
/// Notificador de gate no worker.
///
/// LIMITACAO CONHECIDA: o hub SignalR vive no processo da API, e o worker roda em processo
/// separado — nao ha como empurrar o evento daqui. O gate continua sendo **persistido**
/// normalmente, entao a tela o encontra pela consulta; o que se perde e o push imediato.
///
/// Se o atraso incomodar, o caminho e o worker avisar a API (endpoint interno) em vez de tentar
/// falar SignalR daqui. Registrado como pendencia da RIC-119, nao como detalhe esquecido.
/// </summary>
public sealed class LoggingGateNotifier : IGateNotifier
{
  private readonly ILogger<LoggingGateNotifier> _logger;

  public LoggingGateNotifier(ILogger<LoggingGateNotifier> logger) => _logger = logger;

  public Task GatePendingAsync(ExecutionGateDto gate, CancellationToken ct = default)
  {
    _logger.LogInformation(
      "Gate {GateId} pendente na execucao {ExecutionId}; sem push em tempo real a partir do worker.",
      gate.Id, gate.ExecutionId);
    return Task.CompletedTask;
  }

  public Task GateDecidedAsync(ExecutionGateDto gate, CancellationToken ct = default)
  {
    _logger.LogInformation("Gate {GateId} decidido: {Verdict}.", gate.Id, gate.Verdict);
    return Task.CompletedTask;
  }
}
