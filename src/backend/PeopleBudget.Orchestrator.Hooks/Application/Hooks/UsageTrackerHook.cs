using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Services;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Stop, SubagentStop e SessionEnd — reporta ao Portal os tokens, as voltas e as ferramentas da
/// sessao do harness, para a execucao conduzida pela CLI aparecer com consumo e etapas como uma
/// execucao do MAF. Vale para as quatro CLIs, cada uma pelo arquivo que ela mesma grava
/// (<see cref="CliTranscriptReader"/>): transcript do Claude Code, rollout do Codex, chat do Gemini
/// e events.jsonl do Copilot.
///
/// <para>Cada evento manda o ACUMULADO, lido do arquivo inteiro, e o servidor grava com semantica
/// de set: reenviar e idempotente, e um envio perdido e corrigido pelo seguinte.</para>
///
/// <list type="bullet">
/// <item>Stop e SessionEnd: a sessao principal (agente ativo do estado, ou <c>Harness</c>), com
/// as linhas de subagente excluidas.</item>
/// <item>SubagentStop: uma etapa por subagente, com o transcript proprio dele e o
/// <c>agent_type</c> como agente, sem misturar com a principal.</item>
/// <item>PreToolUse de shell: nao envia nada, so guarda de onde ler a sessao
/// (<see cref="IUsageSessionRegistry.RememberSource"/>). E por ai que o <c>end-activity</c>, que
/// roda como comando de shell e nao como hook, acha o arquivo para mandar o ultimo turno antes
/// de concluir a execucao.</item>
/// </list>
///
/// <para>Sem arquivo da sessao, ou com o arquivo ainda sem consumo, a etapa vai como "nao medido"
/// (tokens desconhecidos, nunca zero): nada e estimado. Custo fica sempre nao reportado, porque
/// nenhuma das quatro CLIs grava dolar.</para>
///
/// <para>Nunca bloqueia: falha de envio vira aviso na telemetria e a sessao segue.</para>
/// </summary>
/// <param name="state">Estado da execucao ativa.</param>
/// <param name="harnessMode">Modo do harness da sessao.</param>
/// <param name="reporter">Envio para a API.</param>
/// <param name="sessions">Numeracao das sessoes na execucao.</param>
/// <param name="clock">Relogio; nulo usa o do sistema.</param>
/// <param name="locator">Acha o arquivo da sessao pelo id; nulo usa as pastas do usuario.</param>
public sealed class UsageTrackerHook(
  IExecutionState state,
  Func<string?, EHarnessMode> harnessMode,
  IStepRunReporter reporter,
  IUsageSessionRegistry sessions,
  Func<DateTimeOffset>? clock = null,
  CliSessionLocator? locator = null) : IHook
{
  /// <summary>Agente da sessao principal quando o estado nao informa outro.</summary>
  public const string MainAgentName = "Harness";

  /// <summary>Agente do subagente quando a CLI nao informa o tipo.</summary>
  public const string UnknownSubagentName = "Subagent";

  /// <summary>Resumo da etapa quando a CLI nao entrega arquivo da sessao.</summary>
  public const string NoTranscriptSummary = HarnessUsageReports.NoTranscriptSummary;

  private readonly HarnessUsageReports _reports = new(locator, clock);

  /// <inheritdoc />
  public string Name => "usage_tracker";

  /// <inheritdoc />
  public HookDecision Execute(HookPayload payload)
  {
    if (harnessMode(payload.SessionId) != EHarnessMode.On) return HookDecision.Allow();

    var executionId = state.ExecutionId;
    if (string.IsNullOrWhiteSpace(executionId)) return HookDecision.Allow();

    var eventName = HookEventPlan.Canonical(payload.HookEventName ?? string.Empty);
    var sessionKey = HarnessSessionKey.Of(payload.SessionId);

    if (string.Equals(eventName, "PreToolUse", StringComparison.OrdinalIgnoreCase))
    {
      sessions.RememberSource(executionId, sessionKey, payload.SessionId, payload.TranscriptPath);
      return HookDecision.Allow();
    }

    var isSubagent = string.Equals(eventName, "SubagentStop", StringComparison.OrdinalIgnoreCase);
    var isMain = string.Equals(eventName, "Stop", StringComparison.OrdinalIgnoreCase)
      || string.Equals(eventName, "SessionEnd", StringComparison.OrdinalIgnoreCase);
    if (!isSubagent && !isMain) return HookDecision.Allow();

    if (isMain) sessions.RememberSource(executionId, sessionKey, payload.SessionId, payload.TranscriptPath);

    var ordinal = Math.Max(1, sessions.OrdinalOf(executionId, sessionKey));
    var report = isSubagent ? SubagentReport(payload, ordinal) : MainReport(payload, ordinal);
    if (report is null) return HookDecision.Allow();

    return reporter.Report(executionId, report)
      ? HookDecision.Allow()
      : new HookDecision(EHookAction.Allow, $"consumo da etapa {report.AgentName} nao enviado ao Portal (API indisponivel).");
  }

  /// <summary>Acumulado da sessao principal (agente ativo do estado, ou <c>Harness</c>).</summary>
  private ExternalStepRunReport? MainReport(HookPayload payload, int ordinal)
  {
    var agent = string.IsNullOrWhiteSpace(state.ActiveAgent) ? MainAgentName : state.ActiveAgent.Trim();
    return _reports.Main(agent, ordinal, payload.TranscriptPath, payload.SessionId);
  }

  /// <summary>
  /// Acumulado de um subagente, pelo transcript proprio dele. Sem esse transcript nao ha como
  /// separar o consumo do subagente do da sessao, entao nada e enviado.
  /// </summary>
  private ExternalStepRunReport? SubagentReport(HookPayload payload, int ordinal)
  {
    if (string.IsNullOrWhiteSpace(payload.AgentTranscriptPath)) return null;
    var agent = string.IsNullOrWhiteSpace(payload.AgentType) ? UnknownSubagentName : payload.AgentType.Trim();
    return _reports.Subagent(agent, ordinal, SubagentIndex(payload.AgentTranscriptPath), payload.AgentTranscriptPath);
  }

  /// <summary>
  /// Posicao do subagente na sessao (1, 2...), pela ordem de criacao dos transcripts de
  /// subagente na mesma pasta. Sem estado: o mesmo subagente sempre cai no mesmo turno, e um
  /// subagente novo entra depois dos anteriores.
  /// </summary>
  /// <param name="agentTranscriptPath">Transcript do subagente.</param>
  public static int SubagentIndex(string agentTranscriptPath)
  {
    try
    {
      var directory = Path.GetDirectoryName(agentTranscriptPath);
      if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return 1;

      var siblings = new DirectoryInfo(directory)
        .GetFiles("*.jsonl")
        .OrderBy(f => f.CreationTimeUtc)
        .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
        .Select(f => f.FullName)
        .ToList();

      var target = Path.GetFullPath(agentTranscriptPath);
      var index = siblings.FindIndex(p => string.Equals(p, target, StringComparison.OrdinalIgnoreCase));
      return index < 0 ? siblings.Count + 1 : index + 1;
    }
    catch (Exception)
    {
      return 1;
    }
  }
}
