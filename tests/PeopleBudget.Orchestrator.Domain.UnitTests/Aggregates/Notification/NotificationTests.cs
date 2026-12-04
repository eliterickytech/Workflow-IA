using PeopleBudget.Orchestrator.Domain.Enums;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Notification;

/// <summary>
/// Cobre o aggregate Notification (RIC-96): fabrica com validacoes, marcar como
/// lida (idempotente + bump de UpdatedAt) e soft-delete.
/// </summary>
public class NotificationTests
{
  private static NotificationAggregate NewNotification()
    => NotificationAggregate.Create(
      Guid.NewGuid(), Guid.NewGuid(), " Titulo ", " Corpo ", ENotificationCategory.Success);

  [Fact]
  public void Create_HappyPath_SetsDefaultsAndTrims()
  {
    var projectId = Guid.NewGuid();
    var userId = Guid.NewGuid();

    var n = NotificationAggregate.Create(projectId, userId, " Titulo ", " Corpo ", ENotificationCategory.Success);

    Assert.NotEqual(Guid.Empty, n.Id.Value);
    Assert.Equal(projectId, n.ProjectId);
    Assert.Equal(userId, n.UserId);
    Assert.Equal("Titulo", n.Title);
    Assert.Equal("Corpo", n.Content);
    Assert.Equal(ENotificationCategory.Success, n.Category);
    Assert.True(n.IsActive);
    Assert.False(n.IsRead);
    Assert.Equal(n.CreatedAt, n.UpdatedAt);
  }

  [Fact]
  public void Create_NullContent_BecomesEmpty()
  {
    var n = NotificationAggregate.Create(
      Guid.NewGuid(), Guid.NewGuid(), "Titulo", null!, ENotificationCategory.Info);

    Assert.Equal(string.Empty, n.Content);
  }

  [Fact]
  public void Create_EmptyProject_Throws()
    => Assert.Throws<ArgumentException>(() => NotificationAggregate.Create(
      Guid.Empty, Guid.NewGuid(), "T", "C", ENotificationCategory.Info));

  [Fact]
  public void Create_EmptyUser_Throws()
    => Assert.Throws<ArgumentException>(() => NotificationAggregate.Create(
      Guid.NewGuid(), Guid.Empty, "T", "C", ENotificationCategory.Info));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Create_BlankTitle_Throws(string? title)
    => Assert.Throws<ArgumentException>(() => NotificationAggregate.Create(
      Guid.NewGuid(), Guid.NewGuid(), title!, "C", ENotificationCategory.Info));

  [Fact]
  public void MarkAsRead_SetsReadAndBumpsUpdatedAt()
  {
    var n = NewNotification();
    var createdUpdatedAt = n.UpdatedAt;

    n.MarkAsRead();

    Assert.True(n.IsRead);
    Assert.True(n.UpdatedAt >= createdUpdatedAt);
  }

  [Fact]
  public void MarkAsRead_WhenAlreadyRead_IsIdempotent()
  {
    var n = NewNotification();
    n.MarkAsRead();
    var afterFirst = n.UpdatedAt;

    n.MarkAsRead();

    Assert.True(n.IsRead);
    Assert.Equal(afterFirst, n.UpdatedAt);
  }

  [Fact]
  public void Deactivate_SetsInactive()
  {
    var n = NewNotification();

    n.Deactivate();

    Assert.False(n.IsActive);
  }

  [Fact]
  public void Create_WithoutSourceKey_IsNull()
    => Assert.Null(NewNotification().SourceKey);

  [Fact]
  public void Create_WithSourceKey_SetsAndTrims()
  {
    var n = NotificationAggregate.Create(
      Guid.NewGuid(), Guid.NewGuid(), "T", "C", ENotificationCategory.Warning, "  catalog-drift  ");

    Assert.Equal("catalog-drift", n.SourceKey);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Create_BlankSourceKey_IsNull(string sourceKey)
    => Assert.Null(NotificationAggregate.Create(
      Guid.NewGuid(), Guid.NewGuid(), "T", "C", ENotificationCategory.Info, sourceKey).SourceKey);

  [Fact]
  public void Refresh_UpdatesContentAndBumpsUpdatedAt_KeepsReadState()
  {
    var n = NewNotification();
    n.MarkAsRead();
    var before = n.UpdatedAt;

    n.Refresh(" Novo titulo ", " Novo corpo ", ENotificationCategory.Error);

    Assert.Equal("Novo titulo", n.Title);
    Assert.Equal("Novo corpo", n.Content);
    Assert.Equal(ENotificationCategory.Error, n.Category);
    Assert.True(n.UpdatedAt >= before);
    Assert.True(n.IsRead);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Refresh_BlankTitle_Throws(string? title)
    => Assert.Throws<ArgumentException>(() => NewNotification().Refresh(title!, "C", ENotificationCategory.Info));
}
