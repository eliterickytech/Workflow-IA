using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.AccessRequest;

public class AccessRequestTests
{
  private static AccessRequestAggregate NewRequest()
    => AccessRequestAggregate.Create(ProjectId.CreateNew(), "user@totvs.com.br", "User Name");

  [Fact]
  public void Create_SetsDefaults()
  {
    var areaId = ProjectId.CreateNew();

    var sut = AccessRequestAggregate.Create(areaId, "user@totvs.com.br", "User Name");

    Assert.Equal(areaId, sut.AreaId);
    Assert.Equal("user@totvs.com.br", sut.Email);
    Assert.Equal("User Name", sut.DisplayName);
    Assert.Equal(EAccessRequestStatus.Pending, sut.Status);
    Assert.True(sut.IsPending);
    Assert.Null(sut.UserId);
    Assert.Null(sut.Justification);
    Assert.Null(sut.DecidedBy);
    Assert.Null(sut.DecidedAt);
    Assert.Null(sut.DecisionReason);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    Assert.Empty(sut.DomainEvents);
  }

  [Fact]
  public void Create_NormalizesEmailAndTrimsFields()
  {
    var sut = AccessRequestAggregate.Create(
      ProjectId.CreateNew(), "  User@TOTVS.com.BR  ", "  User Name  ", justification: "  preciso de acesso  ");

    Assert.Equal("user@totvs.com.br", sut.Email);
    Assert.Equal("User Name", sut.DisplayName);
    Assert.Equal("preciso de acesso", sut.Justification);
  }

  [Fact]
  public void Create_WithUserId_SetsIt()
  {
    var userId = UserId.CreateNew();

    var sut = AccessRequestAggregate.Create(ProjectId.CreateNew(), "u@t.com", "U", userId);

    Assert.Equal(userId, sut.UserId);
  }

  [Fact]
  public void Create_WithNullAreaId_Throws()
    => Assert.Throws<ArgumentNullException>(
         () => AccessRequestAggregate.Create(null!, "u@t.com", "U"));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Create_WithEmptyEmail_Throws(string? email)
    => Assert.Throws<ArgumentException>(
         () => AccessRequestAggregate.Create(ProjectId.CreateNew(), email!, "U"));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Create_WithEmptyDisplayName_Throws(string? name)
    => Assert.Throws<ArgumentException>(
         () => AccessRequestAggregate.Create(ProjectId.CreateNew(), "u@t.com", name!));

  [Fact]
  public void AttachUser_SetsUserId()
  {
    var sut = NewRequest();
    var userId = UserId.CreateNew();

    sut.AttachUser(userId);

    Assert.Equal(userId, sut.UserId);
  }

  [Fact]
  public void AttachUser_WithNull_Throws()
    => Assert.Throws<ArgumentNullException>(() => NewRequest().AttachUser(null!));

  [Fact]
  public void Approve_SetsApprovedAndAudit()
  {
    var sut = NewRequest();
    var decidedBy = Guid.NewGuid();

    sut.Approve(decidedBy);

    Assert.Equal(EAccessRequestStatus.Approved, sut.Status);
    Assert.False(sut.IsPending);
    Assert.Equal(decidedBy, sut.DecidedBy);
    Assert.NotNull(sut.DecidedAt);
    Assert.Null(sut.DecisionReason);
  }

  [Fact]
  public void Reject_SetsRejectedWithReasonAndAudit()
  {
    var sut = NewRequest();
    var decidedBy = Guid.NewGuid();

    sut.Reject(decidedBy, "  fora do escopo  ");

    Assert.Equal(EAccessRequestStatus.Rejected, sut.Status);
    Assert.Equal(decidedBy, sut.DecidedBy);
    Assert.NotNull(sut.DecidedAt);
    Assert.Equal("fora do escopo", sut.DecisionReason);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Reject_WithBlankReason_LeavesReasonNull(string? reason)
  {
    var sut = NewRequest();

    sut.Reject(Guid.NewGuid(), reason);

    Assert.Equal(EAccessRequestStatus.Rejected, sut.Status);
    Assert.Null(sut.DecisionReason);
  }

  [Fact]
  public void Approve_WhenAlreadyDecided_Throws()
  {
    var sut = NewRequest();
    sut.Approve(Guid.NewGuid());

    Assert.Throws<DomainException>(() => sut.Approve(Guid.NewGuid()));
  }

  [Fact]
  public void Reject_WhenAlreadyApproved_Throws()
  {
    var sut = NewRequest();
    sut.Approve(Guid.NewGuid());

    Assert.Throws<DomainException>(() => sut.Reject(Guid.NewGuid(), "tarde demais"));
  }

  [Fact]
  public void Approve_WhenAlreadyRejected_Throws()
  {
    var sut = NewRequest();
    sut.Reject(Guid.NewGuid());

    Assert.Throws<DomainException>(() => sut.Approve(Guid.NewGuid()));
  }
}
