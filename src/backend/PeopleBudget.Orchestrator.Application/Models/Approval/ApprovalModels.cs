using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
namespace PeopleBudget.Orchestrator.Application.Models.Approval;

/// <summary>Nivel do gate de aprovacao: por tool (TOOL-level) ou por step do workflow (STEP-level).</summary>
public enum EApprovalLevel
{
  Tool,
  Step
}

/// <summary>Rota de execucao que originou o pedido: CLI dos providers ou API (APITOKEN).</summary>
public enum EApprovalRoute
{
  Cli,
  Api
}

/// <summary>Veredito final de uma solicitacao: liberar ou negar.</summary>
public enum EApprovalDecisionKind
{
  Allow,
  Deny
}

/// <summary>Quem decidiu: humano (gate na UI), a policy deterministica ou o timeout (fail-closed).</summary>
public enum EApprovalDecidedBy
{
  Human,
  Policy,
  Timeout
}

/// <summary>Resultado da policy deterministica: liberar, negar ou escalar para o gate humano.</summary>
public enum EApprovalPolicyOutcome
{
  Allow,
  Deny,
  Ask
}

/// <summary>
/// Solicitacao de aprovacao normalizada (plan.md sec.12.2). Os campos vem de
/// <c>AgentExecutionRequest</c> (STEP-level) ou do hook/driver da CLI (TOOL-level).
/// <paramref name="RequestId"/> e o <c>_id</c> persistido (colecao <c>approval_requests</c>).
/// </summary>
public sealed record ApprovalRequest(
  Guid RequestId,
  EApprovalLevel Level,
  EApprovalRoute Route,
  string? CliTool,
  string? WorkflowName,
  string? StepOrder,
  string? AgentName,
  Guid? ActivityId,
  Guid? ExecutionId,
  Guid SessionId,
  string? Cwd,
  string? ToolName,
  IReadOnlyDictionary<string, object?>? ToolInput,
  string? StepContext);

/// <summary>
/// Decisao sobre uma solicitacao (plan.md sec.12.2). Regra dura: nunca ha estado final
/// "sem decisao" — timeout/erro/rede sempre viram <see cref="EApprovalDecisionKind.Deny"/>
/// com <see cref="EApprovalDecidedBy.Timeout"/> (fail-closed universal).
/// </summary>
public sealed record ApprovalDecision(
  Guid RequestId,
  EApprovalDecisionKind Decision,
  string? Reason,
  IReadOnlyDictionary<string, object?>? ModifiedInput,
  EApprovalDecidedBy DecidedBy,
  DateTime DecidedAt);
