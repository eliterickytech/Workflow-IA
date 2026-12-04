using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Realtime;

/// <summary>
/// Notifica clientes em tempo real sobre mudancas em <see cref="ExecutionGateDto"/>.
/// Implementacao SignalR via Hub OrchestratorHub (broadcast pra todos os
/// clientes autenticados).
/// </summary>
public interface IGateNotifier
{
  Task GatePendingAsync(ExecutionGateDto gate, CancellationToken ct = default);
  Task GateDecidedAsync(ExecutionGateDto gate, CancellationToken ct = default);
}
