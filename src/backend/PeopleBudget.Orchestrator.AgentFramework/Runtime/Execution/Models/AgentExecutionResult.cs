using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;

public record AgentExecutionResult(
  string BackendName,
  bool Success,
  string Output,
  string? Error = null,
  int? ExitCode = null,
  string? StandardOutput = null,
  string? StandardError = null,
  IReadOnlyCollection<MCPToolResult>? ToolInvocations = null,
  bool TimedOut = false,
  /// <summary>Consumo MEDIDO, quando a rota sabe reporta-lo (hoje a CLI com envelope JSON).
  /// Null significa "nao medido" e o chamador cai na estimativa (RIC-227, Frente 5).</summary>
  CliUsage? Usage = null,
  /// <summary>A CLI foi encerrada por passar do teto de voltas da invocacao (RIC-271). Como o
  /// <see cref="TimedOut"/>, sinaliza falha que NAO deve ser repetida.</summary>
  bool TurnLimitExceeded = false,
  /// <summary>Rota que mediu o <see cref="Usage"/> (ex.: <c>cli:claude</c>, <c>api:openai</c>).
  /// Null quando nao houve medicao.</summary>
  string? UsageSource = null);
