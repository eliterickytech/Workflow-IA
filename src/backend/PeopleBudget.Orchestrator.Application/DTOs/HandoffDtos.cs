namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Uma passagem de bastao entre etapas de uma execucao (tela Handoff e Tokens): a entrega de
/// uma etapa do workflow para a seguinte, com o que custou produzi-la.
///
/// <para>Derivada dos <c>stepRuns</c> da execucao, em ordem cronologica: turnos consecutivos
/// da mesma etapa (mesa redonda) formam um bloco so. Cada bloco encerrado vira um handoff para
/// o bloco seguinte; o ultimo, sem sucessor, aguarda o proximo passo ou fecha a execucao.</para>
/// </summary>
/// <param name="Kind"><c>forward</c> (avanca), <c>return</c> (volta por loop de qualidade) ou
/// <c>final</c> (ultima entrega da execucao).</param>
/// <param name="Status"><c>delivered</c> (a etapa seguinte ja recebeu), <c>waiting</c> (encerrada,
/// a seguinte ainda nao comecou: gate ou fila), <c>closed</c> (encerrou a execucao),
/// <c>failed</c> (a etapa falhou) ou <c>interrupted</c> (execucao cancelada ou falha sem sucessor).</param>
/// <param name="Agents">Agentes que atuaram na etapa de origem; mais de um em mesa redonda.</param>
/// <param name="Runs">Registros agrupados na etapa de origem (turnos de mesa redonda).</param>
/// <param name="WaitSeconds">Intervalo entre o fim da entrega e o inicio da etapa seguinte.</param>
/// <param name="Tokens">Tokens consumidos pela etapa de origem para produzir a entrega.</param>
/// <param name="ArtifactPath">Arquivo da entrega, quando o passo declara artefato: e por ele que
/// o handoff vai POR REFERENCIA ao proximo prompt (RIC-227).</param>
public record HandoffDto(
  string Id,
  string ExecutionId,
  string? IssueKey,
  string? IssueTitle,
  string? WorkflowName,
  string ExecutionStatus,
  string FromAgent,
  int FromStepOrder,
  IReadOnlyList<string> Agents,
  string? ToAgent,
  int? ToStepOrder,
  string Kind,
  string Status,
  bool RequiresApproval,
  DateTime StartedAt,
  DateTime HandedOffAt,
  DateTime? ReceivedAt,
  long? WaitSeconds,
  int? DurationSeconds,
  int Tokens,
  decimal CostUsd,
  bool? CostReported,
  int? Turns,
  int Runs,
  int Retries,
  string? OutputSummary,
  string? ArtifactPath,
  string? ExecutionMode);

/// <summary>Handoffs das execucoes da janela, mais recentes primeiro.</summary>
/// <param name="Days">Janela aplicada, em dias.</param>
/// <param name="Executions">Execucoes da janela consideradas (com ou sem handoff).</param>
public record HandoffsDto(int Days, int Executions, IReadOnlyList<HandoffDto> Items);
