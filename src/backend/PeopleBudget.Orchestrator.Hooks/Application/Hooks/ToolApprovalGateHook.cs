using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

/// <summary>
/// Bridge PreToolUse -> gate de approval do orquestrador (RIC-88 T12). Consulta o
/// <see cref="IToolApprovalClient"/> (que bloqueia ate a decisao humana/policy) e traduz para a
/// decisao do hook: Allow libera, Block (exit 2 + motivo no stderr) nega. FAIL-CLOSED em duas
/// camadas: o client ja devolve Deny em qualquer falha, e o Execute captura tudo para NUNCA lancar
/// (o HookRunner converteria excecao em Allow — fail-open — o que aqui e inaceitavel).
/// </summary>
public sealed class ToolApprovalGateHook : IHook
{
  private readonly IToolApprovalClient _approvalClient;

  public ToolApprovalGateHook(IToolApprovalClient approvalClient)
  {
    _approvalClient = approvalClient;
  }

  public string Name => "tool_approval_gate";

  public HookDecision Execute(HookPayload payload)
  {
    try
    {
      if (string.IsNullOrWhiteSpace(payload.ToolName))
        return HookDecision.Allow();

      var outcome = _approvalClient.Decide(new ToolApprovalQuery(
        payload.ToolName, payload.ToolInputJson, payload.SessionId, payload.Cwd));

      return outcome.Allowed
        ? HookDecision.Allow()
        : HookDecision.Block(outcome.Reason ?? $"Tool '{payload.ToolName}' denied by the approval gate.");
    }
    catch (Exception ex)
    {
      return HookDecision.Block($"Approval gate failed for '{payload.ToolName}' (fail-closed): {ex.Message}");
    }
  }
}
