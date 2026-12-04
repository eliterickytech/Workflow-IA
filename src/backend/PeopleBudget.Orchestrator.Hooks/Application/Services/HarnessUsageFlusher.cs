using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Hooks;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>Resultado do envio do acumulado antes de encerrar a execucao.</summary>
/// <param name="Sessions">Sessoes conhecidas da execucao.</param>
/// <param name="Sent">Etapas gravadas pela API.</param>
/// <param name="Tokens">Tokens medidos enviados.</param>
/// <param name="NotMeasured">Sessoes enviadas como "nao medido".</param>
public sealed record UsageFlushResult(int Sessions, int Sent, long Tokens, int NotMeasured);

/// <summary>Envia o consumo acumulado das sessoes da execucao. Nunca lanca.</summary>
public interface IUsageFlusher
{
  /// <summary>Le o arquivo de cada sessao da execucao e envia o acumulado.</summary>
  /// <param name="executionId">Execucao a encerrar.</param>
  UsageFlushResult Flush(string executionId);
}

/// <summary>
/// Envia o ultimo acumulado de cada sessao do harness ANTES do <c>end-activity</c> concluir a
/// execucao.
///
/// <para>Sem isso o ultimo turno se perdia: o Stop desse turno chega depois do encerramento, e a
/// API recusa etapa de execucao terminada (com razao: um Stop atrasado nao pode reabrir etapa de
/// atividade encerrada). O SessionEnd tambem nao ajudava, porque o estado da execucao ativa ja
/// tinha sido apagado. Aqui o <c>end-activity</c> le o mesmo arquivo que o hook leria, achado pelo
/// que o <c>usage_tracker</c> guardou no PreToolUse do proprio comando, e grava o acumulado com a
/// execucao ainda aberta.</para>
/// </summary>
/// <param name="state">Estado da execucao ativa, de onde sai o agente da etapa.</param>
/// <param name="reporter">Envio para a API.</param>
/// <param name="sessions">Sessoes da execucao e o arquivo de cada uma.</param>
/// <param name="reports">Montagem da etapa, a mesma do hook.</param>
public sealed class HarnessUsageFlusher(
  IExecutionState state,
  IStepRunReporter reporter,
  IUsageSessionRegistry sessions,
  HarnessUsageReports? reports = null) : IUsageFlusher
{
  private readonly HarnessUsageReports _reports = reports ?? new HarnessUsageReports();

  /// <inheritdoc />
  public UsageFlushResult Flush(string executionId)
  {
    try
    {
      var known = sessions.SourcesOf(executionId);
      var agent = string.IsNullOrWhiteSpace(state.ActiveAgent) ? UsageTrackerHook.MainAgentName : state.ActiveAgent.Trim();

      int sent = 0, notMeasured = 0;
      long tokens = 0;
      foreach (var source in known)
      {
        var report = _reports.Main(agent, source.Ordinal, source.TranscriptPath, source.SessionId);
        if (report is null || !reporter.Report(executionId, report)) continue;

        sent++;
        if (report.TokensNotMeasured) notMeasured++;
        else tokens += report.TokensUsed;
      }
      return new UsageFlushResult(known.Count, sent, tokens, notMeasured);
    }
    catch (Exception)
    {
      return new UsageFlushResult(0, 0, 0, 0);
    }
  }
}
