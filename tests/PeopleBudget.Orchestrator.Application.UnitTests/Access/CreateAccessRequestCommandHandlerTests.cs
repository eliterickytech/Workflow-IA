using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Application.Commands.Access;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using MembershipEntity = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserProjectMembership;
using AccessRequestAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest.AccessRequest;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Access;

public class CreateAccessRequestCommandHandlerTests
{
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();
  private readonly IAccessRequestRepository _requests = Substitute.For<IAccessRequestRepository>();
  private readonly IRoleRepository _roles = Substitute.For<IRoleRepository>();
  private readonly IEmailQueue _emailQueue = Substitute.For<IEmailQueue>();
  private readonly ILogger<CreateAccessRequestCommandHandler> _logger =
    Substitute.For<ILogger<CreateAccessRequestCommandHandler>>();

  private CreateAccessRequestCommandHandler Handler()
    => new(_projects, _users, _requests, _roles, _emailQueue, _logger);

  private static ProjectAggregate Area(string slug = "financeiro", bool active = true)
  {
    var p = ProjectAggregate.Create("Financeiro", slug, "Area", Guid.NewGuid());
    if (!active) p.Deactivate();
    return p;
  }

  private static CreateAccessRequestCommand Cmd(
    string slug = "financeiro", string email = "novo@totvs.com.br", string name = "Novo", string? just = null)
    => new(new CreateAccessRequestRequest(slug, email, name, just));

  private void NoDuplicate()
    => _requests.GetPendingByEmailAndAreaAsync(Arg.Any<string>(), Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
         .Returns((AccessRequestAggregate?)null);

  [Fact]
  public async Task UnknownSlug_ThrowsAreaNotFound()
  {
    _projects.GetBySlugAsync("x", Arg.Any<CancellationToken>()).Returns((ProjectAggregate?)null);
    await Assert.ThrowsAsync<AreaNotFoundException>(
      () => Handler().Handle(Cmd(slug: "x"), CancellationToken.None));
  }

  [Fact]
  public async Task InactiveArea_ThrowsAreaNotFound()
  {
    _projects.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(Area(active: false));
    await Assert.ThrowsAsync<AreaNotFoundException>(
      () => Handler().Handle(Cmd(), CancellationToken.None));
  }

  [Fact]
  public async Task NewEmail_CreatesPendingWithoutUserId()
  {
    var area = Area();
    _projects.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByEmailAsync("novo@totvs.com.br", Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    NoDuplicate();

    var result = await Handler().Handle(Cmd(), CancellationToken.None);

    Assert.Equal("Pending", result.Status);
    await _requests.Received(1).AddAsync(
      Arg.Is<AccessRequestAggregate>(r => r.UserId == null && r.AreaId == area.Id && r.Email == "novo@totvs.com.br"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExistingUser_NotMember_AttachesUserId()
  {
    var area = Area();
    var user = UserAggregate.CreateWithMembership(
      MembershipEntity.Create(ProjectId.CreateNew(), "ric@totvs.com.br", "hash", null, "Ric"));
    _projects.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByEmailAsync("ric@totvs.com.br", Arg.Any<CancellationToken>()).Returns(user);
    NoDuplicate();

    await Handler().Handle(Cmd(email: "ric@totvs.com.br"), CancellationToken.None);

    await _requests.Received(1).AddAsync(
      Arg.Is<AccessRequestAggregate>(r => r.UserId == user.Id && r.AreaId == area.Id),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExistingUser_AlreadyMember_Throws()
  {
    var area = Area();
    var user = UserAggregate.CreateWithMembership(
      MembershipEntity.Create(area.Id, "ric@totvs.com.br", "hash", null, "Ric"));
    _projects.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByEmailAsync("ric@totvs.com.br", Arg.Any<CancellationToken>()).Returns(user);

    await Assert.ThrowsAsync<AlreadyAreaMemberException>(
      () => Handler().Handle(Cmd(email: "ric@totvs.com.br"), CancellationToken.None));
  }

  [Fact]
  public async Task DuplicatePending_Throws()
  {
    var area = Area();
    _projects.GetBySlugAsync("financeiro", Arg.Any<CancellationToken>()).Returns(area);
    _users.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _requests.GetPendingByEmailAndAreaAsync(Arg.Any<string>(), Arg.Any<ProjectId>(), Arg.Any<CancellationToken>())
      .Returns(AccessRequestAggregate.Create(area.Id, "novo@totvs.com.br", "Novo"));

    await Assert.ThrowsAsync<DuplicateAccessRequestException>(
      () => Handler().Handle(Cmd(), CancellationToken.None));
  }

  [Fact]
  public async Task EmptyEmail_ThrowsArgument()
    => await Assert.ThrowsAsync<ArgumentException>(
         () => Handler().Handle(Cmd(email: "  "), CancellationToken.None));
}
