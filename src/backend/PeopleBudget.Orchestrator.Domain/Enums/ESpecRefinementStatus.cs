namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Lifecycle status of an issue refinement (Spec Assistant).
/// </summary>
public enum ESpecRefinementStatus
{
  /// <summary>Work in progress; never published to the tracker.</summary>
  Draft = 1,

  /// <summary>Published to the tracker at least once.</summary>
  Published = 2,
}
