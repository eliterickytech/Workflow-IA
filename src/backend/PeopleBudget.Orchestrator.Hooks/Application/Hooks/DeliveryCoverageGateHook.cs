using System.Globalization;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Stop (Claude Code, Codex), agentStop (GitHub Copilot), AfterAgent (Gemini CLI): impede o
/// agente de encerrar o turno com tarefa do tecnico.md sem implementacao ou sem parecer valido
/// do CodeReviewer. A regra mora em <see cref="IDeliveryCoverage"/>, a mesma do
/// <c>track_activity end-activity</c>.
///
/// <para>Bloquear o fim do turno faz a CLI abrir outro turno com a instrucao como prompt: o
/// agente continua sozinho. So avalia com execucao ativa e com trabalho iniciado em algum
/// repositorio do tecnico.md, para nao prender conversa de refinamento.</para>
///
/// <para>PR nao verificavel (API ou provedor fora do ar) so avisa aqui: bloquear o turno por
/// falta de rede prenderia o agente sem acao possivel. O end-activity recusa, com override.</para>
///
/// <para>Anti-loop: no maximo <see cref="MaxBlocks"/> bloqueios para o mesmo conjunto de
/// pendencias (hash). Depois so avisa; o encerramento pelo end-activity continua recusando.</para>
///
/// <para>Entrega completa (PR e comentario no tracker) nao libera em silencio: enquanto a execucao
/// estiver aberta no Portal, o fim do turno e bloqueado com a instrucao de concluir a atividade, com
/// o mesmo anti-loop. O estado vem da API (<see cref="IOrchestratorApi.GetExecution"/>): execucao
/// concluida por <c>workflow_api_complete_execution</c> libera mesmo com o estado local ainda
/// presente. Sem resposta da API vale o estado local, que diz que ha execucao ativa.</para>
/// <para>Implementadores lancados pelo Portal encerram somente o proprio turno para o runtime
/// conferir seu plano e abrir o gate humano. Cobrar todos os repositorios ou end-activity aqui
/// faria o backend exigir a entrega futura do frontend. A validacao global permanece no
/// encerramento da atividade; sessoes manuais continuam usando este gate.</para>
/// </summary>
public sealed class DeliveryCoverageGateHook(
  IExecutionState state, IDeliveryCoverage coverage, IMessageTemplates templates, IOrchestratorApi? api = null,
  Func<string?>? portalAgent = null) : IHook
{
  /// <summary>Status da execucao no Portal que dispensam o pedido de fechamento.</summary>
  private static readonly HashSet<string> ClosedStatus = new(StringComparer.OrdinalIgnoreCase)
  { "Completed", "Failed", "Cancelled", "Rejected", "3", "4", "5", "7" };

  /// <summary>Bloqueios seguidos permitidos para as mesmas pendencias.</summary>
  public const int MaxBlocks = 3;

  private const string HashFlag = "coverageGateHash";
  private const string CountFlag = "coverageGateBlocks";

  public string Name => "delivery_coverage_gate";

  public HookDecision Execute(HookPayload payload)
  {
    var launchedAgent = portalAgent is null ? Environment.GetEnvironmentVariable(CliExecutionRole.AgentEnvVar) : portalAgent();
    if (launchedAgent is "ExpertDeveloper" or "FrontendSpecialist")
      return HookDecision.Allow();
    if (!state.HasActiveExecution) return HookDecision.Allow();
    var issue = state.ActiveIssue;
    if (string.IsNullOrWhiteSpace(issue)) return HookDecision.Allow();

    var verdict = coverage.Evaluate(issue, state.StartedAt, state.ExecutionId);
    if (verdict.Status == EDeliveryCoverageStatus.DeliveryComplete)
      return ExecutionClosed() ? HookDecision.Allow() : BlockOnce(issue, verdict);
    if (verdict.Status == EDeliveryCoverageStatus.WorkspaceUnverifiable)
      return HookDecision.Warn(verdict.Message);
    if (!verdict.Blocks || !verdict.WorkStarted) return HookDecision.Allow();
    if (verdict.SoftOnTurnEnd) return HookDecision.Warn(verdict.Message);
    return BlockOnce(issue, verdict);
  }

  /// <summary>A API confirma que a execucao ja terminou.</summary>
  private bool ExecutionClosed()
  {
    if (api is null || state.ExecutionId is not { } executionId) return false;
    return api.GetExecution(executionId)?.Status is { } status && ClosedStatus.Contains(status);
  }

  /// <summary>Bloqueia com anti-loop: depois de <see cref="MaxBlocks"/> bloqueios para o mesmo hash, so avisa.</summary>
  private HookDecision BlockOnce(string issue, DeliveryCoverageVerdict verdict)
  {
    var count = state.GetFlag(HashFlag) == verdict.Hash
      && int.TryParse(state.GetFlag(CountFlag), NumberStyles.Integer, CultureInfo.InvariantCulture, out var previous)
        ? previous
        : 0;

    if (count >= MaxBlocks)
    {
      if (verdict.Status == EDeliveryCoverageStatus.DeliveryComplete) return HookDecision.Warn(verdict.Message);
      return HookDecision.Warn(verdict.Message + "\n\n" + TemplateText.Substitute(
        templates.Load(Name, "warn-loop-limit"),
        ("ISSUE", issue), ("COUNT", count.ToString(CultureInfo.InvariantCulture))));
    }

    state.SetFlag(HashFlag, verdict.Hash);
    state.SetFlag(CountFlag, (count + 1).ToString(CultureInfo.InvariantCulture));
    return HookDecision.Block(verdict.Message);
  }
}
