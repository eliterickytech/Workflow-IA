using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.User;

public class UserProjectWorkspaceTests
{
  [Fact]
  public void Create_SetsAllFields_AndTrimsLocalPath()
  {
    var userId = UserId.CreateNew();
    var subProjectId = SubProjectId.CreateNew();
    var createdBy = Guid.NewGuid();

    var sut = UserProjectWorkspace.Create(userId, subProjectId, "  C:/repo/ui  ", createdBy);

    Assert.NotNull(sut.Id);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Equal(userId, sut.UserId);
    Assert.Equal(subProjectId, sut.SubProjectId);
    Assert.Equal("C:/repo/ui", sut.LocalPath);
    Assert.True(sut.IsActive);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.True((DateTime.UtcNow - sut.CreatedAt).TotalMinutes < 1);
  }

  [Fact]
  public void Create_GeneratesDistinctIds()
  {
    var userId = UserId.CreateNew();
    var subProjectId = SubProjectId.CreateNew();

    var a = UserProjectWorkspace.Create(userId, subProjectId, "/a", Guid.NewGuid());
    var b = UserProjectWorkspace.Create(userId, subProjectId, "/b", Guid.NewGuid());

    Assert.NotEqual(a.Id, b.Id);
  }
}
