using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;

public class UserProjectWorkspace : AggregateRoot<UserProjectWorkspaceId>
{
  public UserId UserId { get; private set; } = default!;
  public SubProjectId SubProjectId { get; private set; } = default!;
  public string LocalPath { get; private set; } = default!;
  public bool IsActive { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }

  private UserProjectWorkspace() { }

  public static UserProjectWorkspace Create(
    UserId userId,
    SubProjectId subProjectId,
    string localPath,
    Guid createdBy)
  {
    return new UserProjectWorkspace
    {
      Id = UserProjectWorkspaceId.CreateNew(),
      UserId = userId,
      SubProjectId = subProjectId,
      LocalPath = localPath.Trim(),
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }
}
