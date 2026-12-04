using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>Destino de uma aprovacao humana: avanca no grafo sem disparar rotas tecnicas de retorno.</summary>
public static class WorkflowHandoffPolicy
{
  public static List<int> Targets(Workflow workflow, WorkflowStep step,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
  {
    if (workflow.CatalogKey == "sdd-simple" && step.AgentName == "RequirementsAnalyst"
      && (fields is null || !fields.TryGetValue("scope", out var scopes)
        || !scopes.Any(s => s is "backend" or "frontend"))) return [step.Order];
    var ordered = workflow.Steps.OrderBy(s => s.Order).ToList();
    var conditional = step.Routes.Where(r => !r.IsDefault && r.Matches(fields, EStepVerdict.Delivered)).ToList();
    var ids = conditional.Count > 0 ? conditional.Select(r => r.TargetStepId).ToList()
      : step.Routes.FirstOrDefault(r => r.IsDefault) is { } fallback ? [fallback.TargetStepId]
      : step.NextStepIdOnSuccess is { } nextId ? [nextId] : [];
    var targets = ordered.Where(s => s.Order > step.Order && ids.Contains(s.Id)).Select(s => s.Order).Distinct().ToList();
    if (targets.Count == 0 && ordered.FirstOrDefault(s => s.Order > step.Order) is { } next) targets.Add(next.Order);
    return targets;
  }
}
