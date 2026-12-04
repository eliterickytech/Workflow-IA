using PeopleBudget.Orchestrator.Application.Commands.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Auth;

// Cobre RequestAccessCommandHandler: validacao de e-mail/nome, e-mail duplicado,
// ausencia de projeto, criacao pendente e fallback a projeto inativo.
public class RequestAccessCommandHandlerTests
{
  private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
  private readonly IProjectRepository _projectRepository = Substitute.For<IProjectRepository>();

  private RequestAccessCommandHandler NewHandler() => new(_userRepository, _projectRepository);

  private static ProjectAggregate ActiveProject()
    => ProjectAggregate.Create("Ativo", "ativo", "desc", Guid.NewGuid());

  private static ProjectAggregate InactiveProject()
  {
    var p = ProjectAggregate.Create("Inativo", "inativo", "desc", Guid.NewGuid());
    p.Deactivate();
    return p;
  }

  [Fact]
  public async Task Handle_EmptyEmail_ThrowsArgument()
  {
    var handler = NewHandler();
    await Assert.ThrowsAsync<ArgumentException>(() =>
      handler.Handle(new RequestAccessCommand(new RequestAccessRequest("", "Nome")), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_EmptyDisplayName_ThrowsArgument()
  {
    var handler = NewHandler();
    await Assert.ThrowsAsync<ArgumentException>(() =>
      handler.Handle(new RequestAccessCommand(new RequestAccessRequest("new@x.com", "  ")), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_DuplicateEmail_Throws()
  {
    _userRepository.GetByEmailAsync("dup@x.com", Arg.Any<CancellationToken>())
      .Returns(UserAggregate.CreateLocal("dup@x.com", "Dup", "hash"));
    var handler = NewHandler();

    await Assert.ThrowsAsync<DuplicateEmailException>(() =>
      handler.Handle(new RequestAccessCommand(new RequestAccessRequest("Dup@X.com", "Dup")), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_NoProjects_ThrowsDomain()
  {
    _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate>());
    var handler = NewHandler();

    await Assert.ThrowsAsync<DomainException>(() =>
      handler.Handle(new RequestAccessCommand(new RequestAccessRequest("new@x.com", "Nome")), CancellationToken.None));
  }

  [Fact]
  public async Task Handle_HappyPath_CreatesPendingUserAndReturnsResult()
  {
    _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { ActiveProject() });
    UserAggregate? captured = null;
    _userRepository.When(r => r.AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>()))
      .Do(ci => captured = ci.Arg<UserAggregate>());
    var handler = NewHandler();

    var result = await handler.Handle(
      new RequestAccessCommand(new RequestAccessRequest("New@X.com", "  Novo Usuario  ")), CancellationToken.None);

    Assert.Equal("new@x.com", result.Email);
    Assert.Equal("Novo Usuario", result.DisplayName);
    await _userRepository.Received(1).AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
    Assert.NotNull(captured);
    Assert.True(captured!.Projects.First().IsPendingRelease);
  }

  [Fact]
  public async Task Handle_NoActiveProject_FallsBackToFirst()
  {
    var inactive = InactiveProject();
    _userRepository.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
    _projectRepository.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns((IReadOnlyList<ProjectAggregate>)new List<ProjectAggregate> { inactive });
    UserAggregate? captured = null;
    _userRepository.When(r => r.AddAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>()))
      .Do(ci => captured = ci.Arg<UserAggregate>());
    var handler = NewHandler();

    await handler.Handle(
      new RequestAccessCommand(new RequestAccessRequest("new@x.com", "Nome")), CancellationToken.None);

    Assert.Equal(inactive.Id, captured!.Projects.First().ProjectId);
  }
}
