using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Hub SignalR do Portal Admin. Clientes autenticados recebem eventos de
/// execucao em tempo real:
///   - "ExecutionStarted" (ExecutionSummaryDto)
///   - "ExecutionChanged" (ExecutionSummaryDto)
/// Endpoint: /hubs/orchestrator
/// </summary>
[Authorize]
public sealed class OrchestratorHub : Hub
{
}
