using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.Infrastructure.Approval;

/// <summary>
/// Documento de persistencia da colecao <c>approval_requests</c> (plan.md sec.12.8). NAO e um
/// agregado de dominio — e plumbing: espelha <see cref="ApprovalRequest"/> mais a decisao embutida.
/// <c>Id</c> (= RequestId) vira o <c>_id</c> em CSUUID pelo serializer global. Os dicionarios de
/// argumentos ficam como JSON (string) para nao lutar com <c>object?</c> no BSON.
/// </summary>
public sealed class ApprovalDocument
{
  public Guid Id { get; set; }
  public EApprovalLevel Level { get; set; }
  public EApprovalRoute Route { get; set; }
  public string? CliTool { get; set; }
  public string? WorkflowName { get; set; }
  public string? StepOrder { get; set; }
  public string? AgentName { get; set; }
  public Guid? ActivityId { get; set; }
  public Guid? ExecutionId { get; set; }
  public Guid SessionId { get; set; }
  public string? Cwd { get; set; }
  public string? ToolName { get; set; }
  public string? ToolInputJson { get; set; }
  public string? StepContext { get; set; }

  public bool Resolved { get; set; }
  public DateTime CreatedAt { get; set; }

  public EApprovalDecisionKind? DecisionKind { get; set; }
  public string? DecisionReason { get; set; }
  public string? ModifiedInputJson { get; set; }
  public EApprovalDecidedBy? DecidedBy { get; set; }
  public DateTime? DecidedAt { get; set; }
}
