using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public sealed record AgentPlanCriterionInput(string CriterionId, IReadOnlyList<string> Tasks);
public sealed record AgentPlanTask(string Id, string CriterionId, string Title);
public sealed record AgentDevelopmentPlan(int StepOrder, string AgentName, Guid StepRunId,
  string RepositoryPath, Guid? SubProjectId, string? SubProjectName, bool Registered,
  int Revision, List<string> CriterionIds, List<AgentPlanTask> Tasks, string? NoImpactReason = null);

public partial class ExecutionChecklist
{
  private List<AgentDevelopmentPlan> _agentPlans = new();
  public IReadOnlyList<AgentDevelopmentPlan> AgentPlans => _agentPlans.AsReadOnly();
  public static string AgentPlanPath(int order, string agent) => $"plans/{order}-{agent}/plan.md";

  public void InitializeAgentPlans(IEnumerable<(int Order, string Agent)> stages, DateTime now, bool removeUnstartedOutsideScope = false)
  {
    var before = _agentPlans.Count;
    var implementers = stages.Where(s => StageChecklistPolicy.IsImplementer(s.Agent)).ToList();
    var removed = removeUnstartedOutsideScope ? _agentPlans.RemoveAll(p => p.StepRunId == Guid.Empty && !p.Registered
      && implementers.All(s => s.Order != p.StepOrder)) : 0;
    foreach (var stage in implementers)
      if (_agentPlans.All(p => p.StepOrder != stage.Order))
        _agentPlans.Add(new(stage.Order, stage.Agent, Guid.Empty, "", null, null, false, 0, [], []));
    if ((_agentPlans.Count > 0 || removeUnstartedOutsideScope) && (StagePolicyVersion < 2 || before != _agentPlans.Count || removed > 0)) { StagePolicyVersion = 2; Touch(now); }
  }

  public void BindAgentPlan(int order, Guid runId, string repository, Guid? subProjectId, string? subProjectName, DateTime now)
  {
    var index = _agentPlans.FindIndex(p => p.StepOrder == order);
    if (index < 0) throw new DomainException("Etapa sem planejamento de implementacao.");
    var plan = _agentPlans[index];
    if (plan.StepRunId == runId && plan.RepositoryPath == repository) return;
    if (plan.Registered && plan.RepositoryPath != repository)
      throw new DomainException("O repositorio do plano mudou. Revise o planejamento antes de continuar.");
    _agentPlans[index] = plan with { StepRunId = runId, RepositoryPath = repository,
      SubProjectId = subProjectId, SubProjectName = subProjectName };
    Touch(now);
  }

  public void SetAgentPlan(int order, Guid runId, IReadOnlyList<AgentPlanCriterionInput> criteria, string? noImpactReason, DateTime now)
  {
    var index = _agentPlans.FindIndex(p => p.StepOrder == order && p.StepRunId == runId);
    if (index < 0 || string.IsNullOrWhiteSpace(_agentPlans[index].RepositoryPath))
      throw new DomainException("O runtime precisa vincular a tentativa e o repositorio antes de registrar o plano.");
    var plan = _agentPlans[index];
    var ids = criteria.Select(c => c.CriterionId).ToList();
    if (ids.Count != ids.Distinct(StringComparer.Ordinal).Count()
      || ids.Except(Items.Where(i => i.Kind == EChecklistItemKind.Criterion).Select(i => i.Id), StringComparer.Ordinal).Any())
      throw new DomainException("Selecione CAs originais validos, sem duplicacoes.");
    if (ids.Count == 0 && string.IsNullOrWhiteSpace(noImpactReason))
      throw new DomainException("Plano sem CAs exige justificativa de ausencia de impacto para aprovacao humana.");
    var tasks = new List<AgentPlanTask>();
    foreach (var criterion in criteria)
    {
      var titles = criterion.Tasks.Select(CleanTitle).Where(t => t.Length > 0).Distinct().ToList();
      if (titles.Count == 0) throw new DomainException("Cada CA do agente precisa de ao menos uma tarefa verificavel.");
      foreach (var title in titles) tasks.Add(new($"task-{tasks.Count + 1}", criterion.CriterionId, title));
    }
    if (tasks.Count > MaxDynamicItems) throw new DomainException($"No maximo {MaxDynamicItems} tarefas por agente.");
    if (plan.Registered && plan.CriterionIds.SequenceEqual(ids) && plan.Tasks.SequenceEqual(tasks)
      && plan.NoImpactReason == noImpactReason) return;
    if (plan.Registered && _stageEvidence.Any(e => e.StepOrder == order && e.StepRunId == runId && e.ItemId.StartsWith("task-") && e.Succeeded))
      throw new DomainException("Preserve o plano com tarefas ja executadas; solicite ajuste humano antes de substitui-lo.");
    _agentPlans[index] = plan with { Registered = true, Revision = plan.Revision + 1,
      CriterionIds = ids, Tasks = tasks, NoImpactReason = noImpactReason };
    Touch(now);
  }

  public bool IsAgentItemChecked(AgentDevelopmentPlan plan, string itemId)
    => _stageEvidence.LastOrDefault(e => e.StepOrder == plan.StepOrder && e.StepRunId == plan.StepRunId && e.ItemId == itemId && e.PlanRevision == plan.Revision)?.Succeeded == true
      && (!plan.CriterionIds.Contains(itemId) || plan.Tasks.Where(t => t.CriterionId == itemId).All(t => IsAgentItemChecked(plan, t.Id)));

  public bool IsCriterionComplete(string id)
  {
    if (_agentPlans.Count == 0) return Items.Single(i => i.Id == id).Checked;
    var owners = _agentPlans.Where(p => p.Registered && p.CriterionIds.Contains(id)).ToList();
    return _agentPlans.All(p => p.Registered) && owners.Count > 0 && owners.All(p => IsAgentItemChecked(p, id));
  }

  public bool IsInStageScope(int order, string id)
    => CurrentAcceptanceScope(order) is not { ApprovedAt: not null } scope || scope.ApprovedCriterionIds!.Contains(id);

  public void CheckAgentItem(int order, Guid runId, string agent, string itemId, string evidence, bool succeeded, DateTime now)
  {
    var plan = _agentPlans.SingleOrDefault(p => p.StepOrder == order && p.StepRunId == runId && p.AgentName == agent && p.Registered)
      ?? throw new DomainException("Registre o plano da propria tentativa antes de marcar suas tarefas ou CAs.");
    var task = plan.Tasks.SingleOrDefault(t => t.Id == itemId);
    var criterionId = task?.CriterionId ?? itemId;
    if (!plan.CriterionIds.Contains(criterionId)) throw new DomainException("O item nao pertence ao plano deste agente.");
    if (AcceptanceApprovalRequired && CurrentAcceptanceScope(order)?.ApprovedAt is null)
      throw new DomainException("Aguarde a aprovacao humana do plano deste agente antes de desenvolver.");
    if (!IsInStageScope(order, criterionId)) throw new DomainException("CA fora do escopo aprovado desta etapa.");
    if (succeeded && task is null && plan.Tasks.Where(t => t.CriterionId == itemId).Any(t => !IsAgentItemChecked(plan, t.Id)))
      throw new DomainException("Conclua e registre evidencia das tarefas deste CA antes de confirma-lo.");
    if (string.IsNullOrWhiteSpace(evidence) || evidence.Trim().Length < MinEvidenceChars)
      throw new DomainException("Informe evidencia verificavel da tarefa ou CA.");
    _stageEvidence.Add(StageChecklistEvidence.Create(order, runId, agent, itemId, Truncate(evidence.Trim(), MaxEvidenceChars), false, now, succeeded, plan.Revision));
    Touch(now);
  }
}
