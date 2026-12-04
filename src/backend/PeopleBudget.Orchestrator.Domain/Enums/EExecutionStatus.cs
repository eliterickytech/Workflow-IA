namespace PeopleBudget.Orchestrator.Domain.Enums;

public enum EExecutionStatus
{
  Pending = 1,
  Running = 2,
  Completed = 3,
  Failed = 4,
  Cancelled = 5,
  AwaitingApproval = 6,
  Rejected = 7
}
