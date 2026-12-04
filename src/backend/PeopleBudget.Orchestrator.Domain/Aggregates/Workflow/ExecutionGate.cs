using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Gate de aprovacao registrado pelo hook do workflow (ex.: Mesa Redonda
/// encerrada com consenso, PO Final aguardando verdict). Persistido na
/// collection `execution_gates`.
///
/// Fluxo:
///   1. Hook chama `track_activity.py request-approval --activity-id X
///      --gate "mesa-redonda" --details {...}` (POST cria doc com status=Pending)
///   2. SignalR notifica Portal Admin
///   3. Operador decide via UI -> POST decide (status=Decided + verdict)
///   4. Hook em `wait-decision` (polling) ve decided -> sai com exit code
///      apropriado, CLI continua o workflow
///
/// Verdict e string livre — convencoes por workflow: "approved"/"rejected"
/// (binario), ou "ENTREGUE"/"AJUSTAR"/"BLOQUEADO" (PO Final).
/// </summary>
public class ExecutionGate : AggregateRoot<Guid>
{
  public Guid ExecutionId { get; private set; }
  /// <summary>Denormalizacao do ActivityId da Execution (facilita query por atividade).</summary>
  public Guid? ActivityId { get; private set; }
  public string GateName { get; private set; } = default!;
  public EGateStatus Status { get; private set; }

  /// <summary>JSON livre — payload do agente que requisitou o gate (votos,
  /// outputs intermediarios, opcoes oferecidas, etc).</summary>
  public string? Details { get; private set; }

  public string? Verdict { get; private set; }
  public string? Comment { get; private set; }
  public List<string>? ApprovedCriterionIds { get; private set; }

  public void RecordApprovedCriteria(IReadOnlyList<string> ids, bool allowEmpty = false)
  {
    if (Status != EGateStatus.Pending || ids.Count == 0 && !allowEmpty) throw new InvalidOperationException("O gate deve estar pendente para registrar os CAs aprovados.");
    ApprovedCriterionIds = ids.ToList();
  }

  public DateTime RequestedAt { get; private set; }
  public string? RequestedBy { get; private set; }
  public DateTime? DecidedAt { get; private set; }
  public DateTime? ObservedDecidedAt { get; private set; }
  public bool ClockSkewAdjusted { get; private set; }
  public Guid? DecidedBy { get; private set; }

  /// <summary>Ordem (inteira) do step que requisitou o gate. Liga o gate ao card
  /// correspondente na timeline. Null em gates legados ou quando nao ha step
  /// ativo no momento da requisicao.</summary>
  public int? StepOrder { get; private set; }

  private ExecutionGate() { }

  public static ExecutionGate Request(
    Guid executionId,
    Guid? activityId,
    string gateName,
    string? details,
    string? requestedBy,
    int? stepOrder = null)
  {
    if (executionId == Guid.Empty)
      throw new ArgumentException("executionId required", nameof(executionId));
    if (string.IsNullOrWhiteSpace(gateName))
      throw new ArgumentException("gateName required", nameof(gateName));

    return new ExecutionGate
    {
      Id = Guid.NewGuid(),
      ExecutionId = executionId,
      ActivityId = activityId,
      GateName = gateName.Trim(),
      Status = EGateStatus.Pending,
      Details = details,
      RequestedAt = DateTime.UtcNow,
      RequestedBy = requestedBy,
      StepOrder = stepOrder,
    };
  }

  /// <summary>Operador decide o gate via Portal Admin.</summary>
  public void Decide(string verdict, string? comment, Guid decidedBy, DateTime? decidedAt = null)
  {
    if (Status != EGateStatus.Pending)
      throw new InvalidOperationException($"Gate '{GateName}' nao esta pending (estado={Status}).");
    if (string.IsNullOrWhiteSpace(verdict))
      throw new ArgumentException("verdict required", nameof(verdict));

    Status = EGateStatus.Decided;
    Verdict = verdict.Trim();
    Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    SetDecisionTime(decidedAt ?? DateTime.UtcNow);
    DecidedBy = decidedBy;
  }

  /// <summary>Workflow cancela o gate (ex.: execucao falhou antes da decisao).</summary>
  public void Cancel()
  {
    if (Status != EGateStatus.Pending) return;
    Status = EGateStatus.Cancelled;
    SetDecisionTime(DateTime.UtcNow);
  }

  /// <summary>Hook em wait-decision marca timeout depois de N segundos.</summary>
  public void TimeOut()
  {
    if (Status != EGateStatus.Pending) return;
    Status = EGateStatus.TimedOut;
    SetDecisionTime(DateTime.UtcNow);
  }

  private void SetDecisionTime(DateTime at)
  {
    ObservedDecidedAt = at.ToUniversalTime();
    ClockSkewAdjusted = ObservedDecidedAt < RequestedAt;
    DecidedAt = ClockSkewAdjusted ? RequestedAt : ObservedDecidedAt;
  }
}
