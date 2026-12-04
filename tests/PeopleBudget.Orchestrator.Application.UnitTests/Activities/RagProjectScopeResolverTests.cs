using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Activities;

public class RagProjectScopeResolverTests
{
  private readonly IProjectRepository _projects = Substitute.For<IProjectRepository>();
  private readonly IRagUserContext _context = Substitute.For<IRagUserContext>();
  private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
  private readonly Project _first = Project.Create("Primeiro", "primeiro", "d", Guid.NewGuid());
  private readonly Project _second = Project.Create("Segundo", "segundo", "d", Guid.NewGuid());

  private RagProjectScopeResolver Sut()
  {
    _projects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { _first, _second });
    return new(_projects, _context, _user);
  }

  [Fact]
  public async Task BackgroundExecutionCannotReadAnotherProjectsKnowledge()
  {
    _context.ProjectId = _first.Id.Value;
    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync([_second.Slug]));
    var result = await Sut().ResolveAsync(null);
    Assert.Equal(_first.Slug, Assert.Single(result.Slugs));
  }

  [Fact]
  public async Task MissingProjectNeverMeansGlobalBackgroundAccess()
    => await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync(null));

  [Fact]
  public async Task UnknownProjectFailsClosed()
    => await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync(["inexistente"]));

  [Fact]
  public async Task AuthenticatedScopeRejectsProjectsOutsideMembership()
  {
    _user.IsAuthenticated.Returns(true);
    _user.ActiveProjectId.Returns(_first.Id.Value);
    _user.GetProjectScopeAsync(null, Arg.Any<CancellationToken>()).Returns(ProjectScope.Of([_first.Id.Value]));
    await Assert.ThrowsAsync<DomainException>(() => Sut().ResolveAsync([_second.Slug]));
  }

  [Fact]
  public async Task GlobalAdminWithAnActiveProjectStillDefaultsToThatProject()
  {
    _user.IsAuthenticated.Returns(true);
    _user.IsGlobalAdmin.Returns(true);
    _user.ActiveProjectId.Returns(_first.Id.Value);
    _user.GetProjectScopeAsync(null, Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    var result = await Sut().ResolveAsync(null);
    Assert.False(result.AllProjects);
    Assert.Equal(_first.Id.Value, Assert.Single(result.ProjectIds));
  }

  [Fact]
  public async Task GlobalAdminWithoutAnActiveProjectCanExplicitlyUseGlobalDiagnostics()
  {
    _context.ProjectId = _first.Id.Value;
    _user.IsAuthenticated.Returns(true);
    _user.IsGlobalAdmin.Returns(true);
    _user.GetProjectScopeAsync(null, Arg.Any<CancellationToken>()).Returns(ProjectScope.All);
    Assert.True((await Sut().ResolveAsync(null)).AllProjects);
    Assert.Null(_context.ProjectId);
  }
}
