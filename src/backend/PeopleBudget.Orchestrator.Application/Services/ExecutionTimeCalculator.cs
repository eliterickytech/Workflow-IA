using PeopleBudget.Orchestrator.Domain.Aggregates.Hooks;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Regras de tempo do Painel Workflow: quanto do relogio da execucao foi dos AGENTES e
/// quanto foi dos HOOKS do harness. Centralizado aqui porque o grafico "Tempo de
/// desenvolvimento" e o drawer de detalhe da tabela ao vivo precisam dizer o MESMO numero
/// para a mesma execucao.
/// </summary>
public static class ExecutionTimeCalculator
{
  /// <summary>
  /// Tempo decorrido pelo agente, em milissegundos.
  ///
  /// <para>Definicao: tempo de relogio em que PELO MENOS UMA etapa de agente (stepRun)
  /// estava aberta — a UNIAO dos intervalos dos stepRuns, nao a soma. Cada stepRun
  /// contribui com o intervalo [StartedAt, fim], onde fim e:</para>
  /// <list type="bullet">
  ///   <item><c>StartedAt + DurationSeconds</c> quando a duracao foi registrada (o caso de
  ///   todo stepRun encerrado: o fim de step e o fechamento por estado terminal sempre a
  ///   gravam);</item>
  ///   <item><c>EndedAt</c> quando ha fim sem duracao (registro antigo);</item>
  ///   <item>etapa ainda aberta: <c>agora</c> enquanto a execucao nao terminou, ou o
  ///   <c>CompletedAt</c> da execucao quando ela ja terminou.</item>
  /// </list>
  /// <para>Etapas puladas (<c>IsSkipped</c>, rota que nao percorreu o passo) ficam de fora:
  /// nada rodou ali. A uniao evita contar duas vezes os turnos de mesa redonda e as etapas
  /// paralelas (fork/join), que somadas passariam do tempo real da execucao. A espera em
  /// gate humano, entre o fim de uma etapa e o inicio da proxima, nao entra.</para>
  /// </summary>
  public static long AgentElapsedMs(WorkflowExecution execution, DateTime nowUtc)
  {
    var intervals = execution.StepRuns
      .Where(r => !r.IsSkipped)
      .Select(r =>
      {
        var start = r.StartedAt;
        var end = RunEnd(r, execution, nowUtc);
        return (Start: start, End: end < start ? start : end);
      })
      .Where(i => i.End > i.Start)
      .OrderBy(i => i.Start)
      .ToList();

    if (intervals.Count == 0) return 0;

    long totalMs = 0;
    var curStart = intervals[0].Start;
    var curEnd = intervals[0].End;
    foreach (var (start, end) in intervals.Skip(1))
    {
      if (start <= curEnd)
      {
        if (end > curEnd) curEnd = end;
        continue;
      }
      totalMs += (long)(curEnd - curStart).TotalMilliseconds;
      curStart = start;
      curEnd = end;
    }
    totalMs += (long)(curEnd - curStart).TotalMilliseconds;
    return totalMs;
  }

  /// <summary>
  /// Tempo decorrido dos hooks, em milissegundos: SOMA de <c>HookEvent.DurationMs</c> dos
  /// eventos gravados com <c>ExecutionId</c> igual ao da execucao. Hooks nao sao exclusivos
  /// do tempo de agente — disparam dentro das etapas —, entao este numero se sobrepoe ao
  /// do agente e NAO deve ser somado a ele.
  /// </summary>
  public static long HookElapsedMs(IEnumerable<HookEvent> events)
    => events.Sum(e => (long)Math.Max(0, e.DurationMs));

  private static DateTime RunEnd(ExecutionStepRun run, WorkflowExecution execution, DateTime nowUtc)
  {
    if (run.DurationSeconds is int seconds)
      return run.StartedAt.AddSeconds(Math.Max(0, seconds));
    if (run.EndedAt is DateTime ended)
      return ended;
    return IsTerminal(execution.Status) && execution.CompletedAt is DateTime completed
      ? completed
      : nowUtc;
  }

  private static bool IsTerminal(EExecutionStatus status)
    => status is EExecutionStatus.Completed
      or EExecutionStatus.Failed
      or EExecutionStatus.Cancelled
      or EExecutionStatus.Rejected;
}
