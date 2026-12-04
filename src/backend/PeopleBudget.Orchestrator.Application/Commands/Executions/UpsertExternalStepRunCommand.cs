using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Grava o acumulado de uma etapa de execucao conduzida por CLI externa (sessao do harness):
/// tokens, voltas e ferramentas lidos do transcript pelo hook <c>usage_tracker</c>, ou informados
/// pela tool <c>workflow_api_record_step</c>.
///
/// <para>Semantica de SET: o chamador envia sempre o total acumulado da etapa, e reenviar o mesmo
/// valor nao altera os totais da execucao.</para>
/// </summary>
/// <param name="ExecutionId">Execucao alvo; precisa ser conduzida pela CLI.</param>
/// <param name="AgentName">Agente da etapa.</param>
/// <param name="StepOrder">Ordem da etapa.</param>
/// <param name="TurnIndex">Turno dentro da etapa; nulo na etapa principal.</param>
/// <param name="StartedAt">Inicio observado.</param>
/// <param name="EndedAt">Fim observado ate agora.</param>
/// <param name="TokensUsed">Tokens acumulados.</param>
/// <param name="CostUsd">Custo acumulado; nulo quando a CLI nao informa (custo nao reportado).</param>
/// <param name="Turns">Voltas de conversa acumuladas.</param>
/// <param name="ApiDurationMs">Tempo de API, quando conhecido.</param>
/// <param name="OutputSummary">Resumo da etapa, ex.: "Edit x3, Bash x5".</param>
/// <param name="ExecutionMode">Modo de execucao; o padrao e Cli.</param>
/// <param name="Usage">Fonte, quebra e marcador de "nao medido"; nulo grava a etapa sem detalhe.</param>
/// <param name="ActorUserId">Usuario autenticado que reportou.</param>
/// <param name="ActorEmail">E-mail do usuario autenticado.</param>
public record UpsertExternalStepRunCommand(
  Guid ExecutionId,
  string AgentName,
  int StepOrder,
  int? TurnIndex,
  DateTime? StartedAt,
  DateTime? EndedAt,
  int TokensUsed,
  decimal? CostUsd = null,
  int? Turns = null,
  long? ApiDurationMs = null,
  string? OutputSummary = null,
  string? ExecutionMode = "Cli",
  string? ActorUserId = null,
  string? ActorEmail = null,
  StepRunUsageDetail? Usage = null) : IRequest<ExecutionDto>
{
  /// <summary>Status devolvido pela tool <c>workflow_api_record_step</c> quando a etapa foi gravada.</summary>
  public const string RecordedStatus = "Recorded";

  /// <summary>
  /// Traduz a chamada da tool <c>workflow_api_record_step</c> neste comando, ou devolve null
  /// quando ela nao descreve uma etapa gravavel: id que nao e GUID, agente vazio, ordem negativa,
  /// ou nem tokens nem saida. Nesses casos a tool mantem o contrato antigo (so o rastro).
  ///
  /// <para>Custo zero vira "nao reportado": a tool recebe 0 por padrao, e zero gravado como
  /// medido diria que a etapa foi gratuita.</para>
  /// </summary>
  /// <param name="executionId">Id da execucao recebido pela tool.</param>
  /// <param name="agentName">Agente informado.</param>
  /// <param name="stepOrder">Ordem informada.</param>
  /// <param name="tokensUsed">Tokens informados.</param>
  /// <param name="costUsd">Custo informado.</param>
  /// <param name="output">Saida do passo.</param>
  /// <param name="actorUserId">Quem chamou, quando conhecido.</param>
  /// <param name="actorEmail">E-mail de quem chamou.</param>
  /// <returns>O comando, ou null quando nao ha etapa valida.</returns>
  public static UpsertExternalStepRunCommand? FromRecordStep(
    string? executionId,
    string? agentName,
    int stepOrder,
    int tokensUsed,
    decimal costUsd,
    string? output,
    string? actorUserId = null,
    string? actorEmail = null)
  {
    if (!Guid.TryParse(executionId, out var id)) return null;
    if (string.IsNullOrWhiteSpace(agentName) || stepOrder < 0 || tokensUsed < 0) return null;
    if (tokensUsed == 0 && string.IsNullOrWhiteSpace(output)) return null;

    return new UpsertExternalStepRunCommand(
      id, agentName.Trim(), stepOrder, TurnIndex: null,
      StartedAt: null, EndedAt: DateTime.UtcNow,
      TokensUsed: tokensUsed,
      CostUsd: costUsd > 0 ? costUsd : null,
      OutputSummary: output,
      ActorUserId: actorUserId,
      ActorEmail: actorEmail);
  }
}

/// <summary>
/// A execucao nao aceita etapa reportada de fora: e conduzida pelo worker (o MAF grava as proprias
/// etapas) ou ja terminou.
/// </summary>
public class ExternalStepRunRejectedException : DomainException
{
  /// <summary>Cria a excecao com o motivo.</summary>
  /// <param name="message">Motivo da recusa.</param>
  public ExternalStepRunRejectedException(string message) : base(message) { }
}
