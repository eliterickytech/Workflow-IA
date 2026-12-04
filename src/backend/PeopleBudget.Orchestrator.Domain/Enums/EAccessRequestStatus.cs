namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Lifecycle status of an area access request (RIC-78). The request starts
/// Pending and is decided by the area administrator into Approved or Rejected.
/// </summary>
public enum EAccessRequestStatus
{
  /// <summary>Awaiting a decision from the area administrator.</summary>
  Pending = 1,

  /// <summary>Approved by the area administrator; area membership granted.</summary>
  Approved = 2,

  /// <summary>Rejected by the area administrator.</summary>
  Rejected = 3,
}
