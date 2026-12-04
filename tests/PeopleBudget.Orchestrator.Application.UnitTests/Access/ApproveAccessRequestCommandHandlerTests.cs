using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.Commands.Access;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using MembershipEntity = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserProjectMembership;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Access;

public class ApproveAccessRequestCommandHandlerTests
{
  private readonly ICurrentUserService _current = Substitute.For<ICurrentUserService>();
  private readonly IAccessRequestRepository _requests = Substitute.For<IAccessRequestRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IAccountEmailService _accountEmail = Substitute.For<IAccountEmailService>();
  private readonly IEmailQueue _emailQueue = Substitute.For<IEmailQueue>();
  private readonly ILogger<ApproveAccessRequestCommandHandler> _logger =
    Substitute.For<ILogger<ApproveAccessRequestCommandHandler>>();

  private ApproveAccessRequestCommandHandler Handler()
    => new(_current, _requests, _users, _projects, _accountEmail, _emailQueue, _logger);

  private static ProjectAggregate Area()
    => ProjectAggregate.Create("Financeiro", "financeiro", "Area", Guid.NewGuid());

  private void AsGlobalAdmin()
  {
    _current.IsAuthenticated.Returns(true);
    _current.IsGlobalAdmin.Returns(true);
    _current.UserId.Returns(Guid.NewGuid());
    _current.Email.Returns("admin@totvs.com.br");
  }

  [Fact]
  public async Task NewPerson_CreatesMembership_SendsSetupEmail_ApprovesRequest()
  {
    var area = Area();
    var ar = AccessRequestAggregate.Create(area.Id, "novo@totvs.com.br", "Novo");
    _requests.GetByIdAsync(Arg.Any<AccessRequestId>(), Arg.Any<CancellationToken>()).Returns(ar);
    _projects.GetByIdAsync(area.Id, Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByEmailAsync("novo@totvs.com.br", Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    AsGlobalAdmin();

    await Handler().Handle(new ApproveAccessRequestCommand(ar.Id.Value.ToString()), CancellationToken.None);

    Assert.Equal(EAccessRequestStatus.Approved, ar.Status);
    await _accountEmail.Received(1).SendAccountActivatedAsync(
      Arg.Any<AccountActivatedEmail>(), Arg.Any<CancellationToken>());
    await _users.Received(1).AddAsync(
      Arg.Is<UserAggregate>(u => u.MembershipByProject(area.Id) != null), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExistingPersonWithPassword_CopiesHash_NoSetupEmail()
  {
    var area = Area();
    var user = UserAggregate.CreateWithMembership(
      MembershipEntity.Create(ProjectId.CreateNew(), "ric@totvs.com.br", "hash", null, "Ric"));
    var ar = AccessRequestAggregate.Create(area.Id, "ric@totvs.com.br", "Ric", user.Id);
    _requests.GetByIdAsync(Arg.Any<AccessRequestId>(), Arg.Any<CancellationToken>()).Returns(ar);
    _projects.GetByIdAsync(area.Id, Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
    AsGlobalAdmin();

    await Handler().Handle(new ApproveAccessRequestCommand(ar.Id.Value.ToString()), CancellationToken.None);

    var membership = user.MembershipByProject(area.Id);
    Assert.NotNull(membership);
    Assert.Equal("hash", membership!.PasswordHash);
    Assert.False(membership.IsPendingRelease);
    Assert.Equal(EAccessRequestStatus.Approved, ar.Status);
    await _accountEmail.DidNotReceive().SendAccountActivatedAsync(
      Arg.Any<AccountActivatedEmail>(), Arg.Any<CancellationToken>());
    await _emailQueue.Received(1).EnqueueAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NotAdminOfArea_Throws403()
  {
    var area = Area();
    var ar = AccessRequestAggregate.Create(area.Id, "novo@totvs.com.br", "Novo");
    _requests.GetByIdAsync(Arg.Any<AccessRequestId>(), Arg.Any<CancellationToken>()).Returns(ar);
    _current.IsAuthenticated.Returns(true);
    _current.IsGlobalAdmin.Returns(false);
    _current.IsProjectAdmin.Returns(true);
    _current.ActiveProjectId.Returns(Guid.NewGuid());

    await Assert.ThrowsAsync<ProjectAccessDeniedException>(
      () => Handler().Handle(new ApproveAccessRequestCommand(ar.Id.Value.ToString()), CancellationToken.None));
  }

  [Fact]
  public async Task UnknownId_ThrowsNotFound()
  {
    _requests.GetByIdAsync(Arg.Any<AccessRequestId>(), Arg.Any<CancellationToken>())
      .Returns((AccessRequestAggregate?)null);

    await Assert.ThrowsAsync<AccessRequestNotFoundException>(
      () => Handler().Handle(new ApproveAccessRequestCommand(Guid.NewGuid().ToString()), CancellationToken.None));
  }
}
