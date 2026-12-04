using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
namespace PeopleBudget.Orchestrator.Application.Models.Auth;

public record LockoutStatus(bool IsLocked, DateTime? LockedUntil, string? Reason)
{
  public static LockoutStatus NotLocked() => new(false, null, null);
  public static LockoutStatus Locked(DateTime until, string reason) => new(true, until, reason);
}
