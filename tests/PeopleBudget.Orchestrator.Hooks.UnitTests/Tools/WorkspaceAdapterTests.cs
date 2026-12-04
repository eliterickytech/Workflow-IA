using NSubstitute;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Files;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

public class WorkspaceAdapterTests
{
  [Fact]
  public void RepositoryPathsFollowThePortalWithoutSynchronizing()
  {
    var api = Substitute.For<IOrchestratorApi>();
    var workspace = new WorkspaceAdapter(api);
    var project = new SessionProject("id", "Portal project", workspace.Slug, "user", true);
    var first = new SessionContext("user", "tester@example.test", "Tester", [], [project], project,
      [new SessionSubProject("sub", "repo", null, false, "original-repo", false)], []);
    var second = first with
    {
      SubProjects = [first.SubProjects[0] with { Path = "updated-repo" }]
    };
    api.GetSessionContext().Returns(SessionContextResult.Ok(first), SessionContextResult.Ok(second),
      SessionContextResult.Failed(ESessionContextFailure.ApiUnreachable));

    Assert.Equal(Path.Combine(workspace.ProjectRoot, "original-repo"), workspace.ProjectRepositories()!["repo"]);
    Assert.Equal(Path.Combine(workspace.ProjectRoot, "updated-repo"), workspace.ProjectRepositories()!["repo"]);
    Assert.Null(workspace.ProjectRepositories());
  }
}
