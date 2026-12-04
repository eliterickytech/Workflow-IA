using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public sealed record StageChecklistDefinition(string Id, string Title, bool SystemOnly = false);

/// <summary>Regras do produto, compartilhadas pela validacao, tools e apresentacao.</summary>
public static class StageChecklistPolicy
{
  public static bool IsImplementer(string name) => name is "ExpertDeveloper" or "FrontendSpecialist";
  public static IReadOnlyList<StageChecklistDefinition> For(string agentName) => agentName switch
  {
    "ExpertDeveloper" => Developer,
    "FrontendSpecialist" => Developer.Where(i => i.Id != "mongo-review").ToArray(),
    "CodeReviewer" => Reviewer,
    "ProductOwnerFinal" => Final,
    _ => [],
  };

  private static readonly StageChecklistDefinition[] Developer =
  [
    new("branch", "Criar a branch a partir da base correta"),
    new("acceptance-plan", "Definir os criterios de aceite do desenvolvimento"),
    new("diff-check", "Conferir no diff se os criterios planejados foram implementados"),
    new("mongo-review", "Validar alteracoes de acesso a dados com o especialista MongoDB"),
    new("pull-request", "Abrir PR seguindo os templates do projeto"),
    new("tracker-comment", "Escrever o resumo no tracker com o link do PR"),
  ];
  private static readonly StageChecklistDefinition[] Reviewer =
  [
    new("scope-review", "Validar se todos os itens planejados foram desenvolvidos"),
    new("inline-comments", "Validar ausencia de comentarios inline no codigo"),
    new("tests-coverage", "Conferir os testes implementados e a aderencia da cobertura"),
  ];
  private static readonly StageChecklistDefinition[] Final =
  [
    new("agents-complete", "Validar se todos os agentes finalizaram suas tarefas"),
    new("business-summary", "Escrever o resumo de negocio da entrega"),
    new("task-finalized", "Tarefa finalizada", SystemOnly: true),
  ];
}

public sealed class StageChecklistEvidence
{
  public int StepOrder { get; private set; }
  public Guid StepRunId { get; private set; }
  public string AgentName { get; private set; } = "";
  public string ItemId { get; private set; } = "";
  public string Evidence { get; private set; } = "";
  public DateTime CheckedAt { get; private set; }
  public bool NotApplicable { get; private set; }
  public bool Succeeded { get; private set; } = true;
  public int? PlanRevision { get; private set; }
  private StageChecklistEvidence() { }
  internal static StageChecklistEvidence Create(int order, Guid runId, string agent, string item,
    string evidence, bool notApplicable, DateTime now, bool succeeded = true, int? planRevision = null) => new()
    { StepOrder = order, StepRunId = runId, AgentName = agent, ItemId = item,
      Evidence = evidence, NotApplicable = notApplicable, CheckedAt = now, Succeeded = succeeded, PlanRevision = planRevision };
}

public partial class ExecutionChecklist
{
  private List<StageChecklistEvidence> _stageEvidence = new();
  public int StagePolicyVersion { get; private set; }
  public IReadOnlyList<StageChecklistEvidence> StageEvidence => _stageEvidence.AsReadOnly();

  /// <summary>Somente checklists novos recebem a politica; historico nao ganha aprovacoes retroativas.</summary>
  public void EnableStagePolicy() => StagePolicyVersion = 1;

  public void CheckStage(int order, Guid runId, string agent, string itemId, string evidence,
    bool notApplicable, DateTime now, bool succeeded = true)
  {
    if (runId == Guid.Empty) throw new DomainException("Tentativa da etapa obrigatoria.");
    var definition = StageChecklistPolicy.For(agent).SingleOrDefault(i => i.Id == itemId)
      ?? throw new DomainException($"Item '{itemId}' nao pertence ao agente {agent}.");
    if (definition.SystemOnly) throw new DomainException("A finalizacao e confirmada somente pelo sistema.");
    EnsureAcceptanceCriteriaBeforeStageItem(agent, itemId, order);
    if (notApplicable && itemId != "mongo-review")
      throw new DomainException("Somente a revisao MongoDB admite nao aplicavel, com justificativa do diff.");
    if (notApplicable && !succeeded)
      throw new DomainException("Um item nao aplicavel nao pode registrar falha.");
    if (string.IsNullOrWhiteSpace(evidence) || evidence.Trim().Length < MinEvidenceChars)
      throw new DomainException("Informe evidencia verificavel para o item da etapa.");
    if (StageChecklistPolicy.IsImplementer(agent) && itemId == "acceptance-plan" && succeeded)
    {
      if (_agentPlans.Count > 0 && !_agentPlans.Any(p => p.StepOrder == order && p.Registered))
        throw new DomainException("Registre os CAs e tarefas do proprio agente antes de confirmar o planejamento.");
      RequestAcceptanceApproval(order, runId, now);
    }
    var previous = _stageEvidence.LastOrDefault(e => e.StepOrder == order && e.StepRunId == runId && e.ItemId == itemId);
    var normalized = Truncate(evidence.Trim(), MaxEvidenceChars);
    if (previous is not null && previous.Succeeded == succeeded && previous.Evidence == normalized
      && previous.NotApplicable == notApplicable) return;
    _stageEvidence.Add(StageChecklistEvidence.Create(order, runId, agent, itemId,
      normalized, notApplicable, now, succeeded));
    Touch(now);
  }

  /// <summary>Resultado negativo nao permite avaliar itens posteriores antes de concluir os CAs.</summary>
  public void EnsureAcceptanceCriteriaBeforeStageItem(string agent, string itemId, int? order = null)
  {
    if (!StageChecklistPolicy.IsImplementer(agent) || itemId is not ("diff-check" or "mongo-review" or "pull-request" or "tracker-comment")) return;
    var plan = _agentPlans.SingleOrDefault(p => p.StepOrder == order);
    if (_agentPlans.Count > 0 && plan is not { Registered: true })
      throw new DomainException("Registre o plano do proprio agente antes de avaliar o diff.");
    if (AcceptanceApprovalRequired && CurrentAcceptanceScope(order)?.ApprovedAt is null)
      throw new DomainException("Aguardando aprovacao humana do plan.md apos o item 2. Nao avalie o item 3 nem os seguintes antes da decisao.");
    var pending = Items.Where(i => i.Kind == EChecklistItemKind.Criterion && (plan is null
      ? !i.Checked && IsCriterionInApprovedScope(i.Id)
      : plan.CriterionIds.Contains(i.Id) && !IsAgentItemChecked(plan, i.Id) && IsInStageScope(plan.StepOrder, i.Id))).ToList();
    if (pending.Count == 0) return;
    throw new DomainException("Antes do passo 3 e dos itens seguintes, retome e conclua os criterios de aceite pendentes: "
      + string.Join("; ", pending.Select(i => $"[{i.Id}] {i.Title}"))
      + ". Este item permanece Pending: nao registre sucesso nem erro antes de atender seus pre-requisitos. "
      + "Retome cada CA na mesma tentativa e registre evidencia verificavel com checklist_check. "
      + "Consulte novamente checklist_get antes de avaliar o item seguinte. Se faltar acesso ou dado real, informe a pendencia no CA ao humano.");
  }
}
