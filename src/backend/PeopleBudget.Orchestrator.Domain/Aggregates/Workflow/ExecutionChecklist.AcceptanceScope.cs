using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public sealed record AcceptanceScopeCriterion(string Id, string Title, bool Implemented, List<string>? Tasks = null);
public sealed record AcceptanceScopeCheckpoint(Guid Id, int StepOrder, Guid StepRunId, DateTime RequestedAt,
  List<AcceptanceScopeCriterion> Criteria, List<string>? ApprovedCriterionIds = null,
  Guid? ApprovedBy = null, DateTime? ApprovedAt = null, Guid? GateId = null, int? PlanRevision = null, string? NoImpactReason = null);

public partial class ExecutionChecklist
{
  private List<AcceptanceScopeCheckpoint> _acceptanceScopes = new();
  public IReadOnlyList<AcceptanceScopeCheckpoint> AcceptanceScopes => _acceptanceScopes.AsReadOnly();
  public bool AcceptanceApprovalRequired { get; private set; }

  public void RequireAcceptanceApproval(DateTime now)
  {
    if (AcceptanceApprovalRequired) return;
    AcceptanceApprovalRequired = true;
    Touch(now);
  }

  public AcceptanceScopeCheckpoint? CurrentAcceptanceScope(int? order = null)
  {
    var scope = _acceptanceScopes.LastOrDefault(s => order is null || s.StepOrder == order);
    var plan = _agentPlans.SingleOrDefault(p => p.StepOrder == (order ?? scope?.StepOrder));
    if (plan is not null && (!plan.Registered || scope?.PlanRevision != plan.Revision)) return null;
    var criteria = Items.Where(i => i.Kind == EChecklistItemKind.Criterion && (plan is null || plan.CriterionIds.Contains(i.Id))).ToList();
    return scope is not null && scope.Criteria.Select(c => (c.Id, c.Title)).SequenceEqual(criteria.Select(c => (c.Id, c.Title))) ? scope : null;
  }

  public void RequestAcceptanceApproval(int order, Guid runId, DateTime now, bool reviseApprovedScope = false)
  {
    if (!AcceptanceApprovalRequired) return;
    var plan = _agentPlans.SingleOrDefault(p => p.StepOrder == order);
    var criteria = Items.Where(i => i.Kind == EChecklistItemKind.Criterion && (plan is null || plan.CriterionIds.Contains(i.Id))).ToList();
    if (criteria.Count == 0 && plan is not { Registered: true, NoImpactReason: not null })
      throw new DomainException("Registre os criterios do plan.md antes da aprovacao humana.");
    var scope = CurrentAcceptanceScope(order);
    if (scope is not null && !reviseApprovedScope && (scope.ApprovedAt is not null || scope.StepRunId == runId)) return;
    _acceptanceScopes.Add(new(Guid.NewGuid(), order, runId, now,
      criteria.Select(c => new AcceptanceScopeCriterion(c.Id, c.Title, plan is null ? c.Checked : IsAgentItemChecked(plan, c.Id),
        plan?.Tasks.Where(t => t.CriterionId == c.Id).Select(t => t.Title).ToList())).ToList(), PlanRevision: plan?.Revision, NoImpactReason: plan?.NoImpactReason));
    Touch(now);
  }

  public void ApproveAcceptanceScope(Guid scopeId, Guid gateId, Guid actor, IReadOnlyList<string>? selected, DateTime now)
  {
    if (actor == Guid.Empty || gateId == Guid.Empty) throw new DomainException("O escopo exige gate e usuario humano autenticado.");
    var requested = _acceptanceScopes.SingleOrDefault(s => s.Id == scopeId);
    var scope = requested is null ? null : CurrentAcceptanceScope(requested.StepOrder);
    if (scope is null || scope.Id != scopeId) throw new DomainException("O plano mudou. Atualize a aprovacao antes de decidir.");
    var ids = selected?.ToList() ?? (scope.Criteria.Any(c => c.Implemented)
      ? scope.Criteria.Where(c => c.Implemented).Select(c => c.Id).ToList() : scope.Criteria.Select(c => c.Id).ToList());
    if (ids.Count == 0 && scope.Criteria.Count > 0 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Count || ids.Except(scope.Criteria.Select(c => c.Id), StringComparer.Ordinal).Any())
      throw new DomainException("Selecione ao menos um CA valido, sem duplicacoes, para o escopo aprovado.");
    if (scope.ApprovedAt is not null)
    {
      if (scope.GateId == gateId && scope.ApprovedBy == actor && scope.ApprovedCriterionIds!.Order().SequenceEqual(ids.Order())) return;
      throw new DomainException("Este escopo ja possui uma decisao humana. Atualize a tela.");
    }
    _acceptanceScopes[_acceptanceScopes.FindIndex(s => s.Id == scopeId)] = scope with
    { ApprovedCriterionIds = ids, ApprovedBy = actor, ApprovedAt = now, GateId = gateId };
    Touch(now);
  }

  public bool IsCriterionInApprovedScope(string id)
  {
    if (_agentPlans.Count > 0)
    {
      var owners = _agentPlans.Where(p => p.Registered && p.CriterionIds.Contains(id)).ToList();
      return owners.Count == 0 || owners.Any(p => IsInStageScope(p.StepOrder, id));
    }
    var scope = CurrentAcceptanceScope();
    return scope?.ApprovedAt is null || scope.ApprovedCriterionIds!.Contains(id, StringComparer.Ordinal);
  }
}
