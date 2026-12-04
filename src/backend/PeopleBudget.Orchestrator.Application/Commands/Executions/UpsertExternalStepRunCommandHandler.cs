using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Grava a etapa reportada pela CLI externa na execucao, para a sessao do harness aparecer no
/// Portal com tokens e etapas como uma execucao do MAF.
///
/// <para>So aceita execucao conduzida pela CLI (<see cref="EExecutionDriver.ExternalCli"/>): na do
/// worker o MAF grava as proprias etapas, e uma segunda fonte contaria o consumo duas vezes.
/// Execucao terminada tambem recusa, para um Stop atrasado nao reabrir etapa de atividade
/// encerrada.</para>
/// </summary>
public class UpsertExternalStepRunCommandHandler
  : IRequestHandler<UpsertExternalStepRunCommand, ExecutionDto>
{
  private const int MaxSummaryLength = 2000;

  private readonly IWorkflowExecutionRepository _executions;
  private readonly ILogger<UpsertExternalStepRunCommandHandler> _logger;

  /// <summary>Cria o handler.</summary>
  /// <param name="executions">Repositorio de execucoes.</param>
  /// <param name="logger">Log.</param>
  public UpsertExternalStepRunCommandHandler(
    IWorkflowExecutionRepository executions,
    ILogger<UpsertExternalStepRunCommandHandler> logger)
  {
    _executions = executions;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task<ExecutionDto> Handle(UpsertExternalStepRunCommand cmd, CancellationToken ct)
  {
    Validate(cmd);

    var execution = await _executions.GetByIdAsync(cmd.ExecutionId, ct)
      ?? throw new ExecutionNotFoundException(cmd.ExecutionId.ToString());

    if (execution.Driver != EExecutionDriver.ExternalCli)
      throw new ExternalStepRunRejectedException(
        $"Execucao '{cmd.ExecutionId}' e conduzida pelo worker; as etapas sao gravadas pelo MAF.");

    if (execution.IsInTerminalState)
      throw new ExternalStepRunRejectedException(
        $"Execucao '{cmd.ExecutionId}' ja terminou ({execution.Status}); etapa nao registrada.");

    var summary = string.IsNullOrWhiteSpace(cmd.OutputSummary)
      ? null
      : cmd.OutputSummary.Length > MaxSummaryLength ? cmd.OutputSummary[..MaxSummaryLength] : cmd.OutputSummary;

    execution.ReportExternalStepRun(
      cmd.AgentName,
      cmd.StepOrder,
      cmd.TurnIndex,
      cmd.StartedAt,
      cmd.EndedAt,
      cmd.TokensUsed,
      cmd.CostUsd,
      cmd.Turns,
      cmd.ApiDurationMs,
      summary,
      string.IsNullOrWhiteSpace(cmd.ExecutionMode) ? "Cli" : cmd.ExecutionMode,
      cmd.Usage);

    await _executions.UpdateAsync(execution, ct);

    _logger.LogDebug(
      "Etapa externa {Agent}/{Step}/{Turn} da execucao {ExecutionId}: {Tokens} tokens (por {Actor}).",
      cmd.AgentName, cmd.StepOrder, cmd.TurnIndex, cmd.ExecutionId, cmd.TokensUsed, cmd.ActorUserId ?? "?");

    return execution.ToDto();
  }

  /// <summary>Recusa o que nao descreve uma etapa: sem agente, ordem negativa ou contagem negativa.</summary>
  /// <param name="cmd">Comando recebido.</param>
  private static void Validate(UpsertExternalStepRunCommand cmd)
  {
    if (string.IsNullOrWhiteSpace(cmd.AgentName))
      throw new ArgumentException("agentName e obrigatorio.", nameof(cmd.AgentName));
    if (cmd.StepOrder < 0)
      throw new ArgumentException("stepOrder nao pode ser negativo.", nameof(cmd.StepOrder));
    if (cmd.TurnIndex is <= 0)
      throw new ArgumentException("turnIndex, quando informado, comeca em 1.", nameof(cmd.TurnIndex));
    if (cmd.TokensUsed < 0)
      throw new ArgumentException("tokensUsed nao pode ser negativo.", nameof(cmd.TokensUsed));
    if (cmd.CostUsd is < 0)
      throw new ArgumentException("costUsd nao pode ser negativo.", nameof(cmd.CostUsd));
    if (cmd.Turns is < 0)
      throw new ArgumentException("turns nao pode ser negativo.", nameof(cmd.Turns));
  }
}
