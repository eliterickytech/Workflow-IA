namespace PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;

public static class TechnicalRefinementFormat
{
  public const string FileName = "tecnico.md";

  public static readonly string[] RetiredTemplates =
  [
    "_shared/templates/sdd/spec-template.md",
    "_shared/templates/sdd/plan-template.md",
    "_shared/templates/sdd/tasks-template.md",
    "_shared/templates/sdd/progress-template.md",
  ];
}
