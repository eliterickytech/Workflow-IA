namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Interview mode of an issue refinement (Spec Assistant).
/// Business produces the user-story document written with the PO;
/// Technical produces the SDD package (spec, plan, tasks and progress).
/// </summary>
public enum ESpecRefinementMode
{
  Business = 1,
  Technical = 2,
}
