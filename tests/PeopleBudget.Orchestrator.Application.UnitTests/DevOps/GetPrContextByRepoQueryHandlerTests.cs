using PeopleBudget.Orchestrator.Application.Queries.DevOps;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.DevOps;

public class GetPrContextByRepoQueryHandlerTests
{
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly IProjectSettingsRepository _projectSettings = Substitute.For<IProjectSettingsRepository>();

  private GetPrContextByRepoQueryHandler Handler() => new(_subProjects, _projectSettings);

  private static SubProject SubWithRepoPath(Guid projectId, string repoPath, string? prTemplateName)
  {
    var sub = SubProject.Create("Management", "Management", "desc", null, repoPath, Guid.NewGuid());
    sub.AttachProject(new ProjectId(projectId));
    sub.SetPrTemplateName(prTemplateName);
    return sub;
  }

  [Fact]
  public async Task ResolvesByRepoPath_ReturnsContextFromDb()
  {
    var projectId = Guid.NewGuid();
    var sub = SubWithRepoPath(projectId, "hr-peoplebudget-management", "hr-peoplebudget/templates/backend-pr-description-template.md");
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { sub });
    _projectSettings.GetByProjectAsync(projectId, Arg.Any<CancellationToken>())
      .Returns(new ProjectSettings
      {
        ProjectId = projectId,
        DevOps = new DevOpsSettings { Organization = "https://dev.azure.com/totvstfs", Project = "HR-PeopleBudget", TargetBranch = "dev" }
      });

    var result = await Handler().Handle(new GetPrContextByRepoQuery("hr-peoplebudget-management"), CancellationToken.None);

    Assert.NotNull(result);
    Assert.Equal("hr-peoplebudget-management", result!.RepoName);
    Assert.Equal("dev", result.TargetBranch);
    Assert.Equal("https://dev.azure.com/totvstfs", result.AzureOrganization);
    Assert.Equal("HR-PeopleBudget", result.AzureProject);
    Assert.Equal("hr-peoplebudget/templates/backend-pr-description-template.md", result.PrTemplateName);
  }

  [Fact]
  public async Task MatchesRepoPathCaseInsensitively()
  {
    var projectId = Guid.NewGuid();
    var sub = SubWithRepoPath(projectId, "hr-peoplebudget-ui", null);
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { sub });
    _projectSettings.GetByProjectAsync(projectId, Arg.Any<CancellationToken>()).Returns((ProjectSettings?)null);

    var result = await Handler().Handle(new GetPrContextByRepoQuery("HR-PeopleBudget-UI"), CancellationToken.None);

    Assert.NotNull(result);
    Assert.Equal("HR-PeopleBudget-UI", result!.RepoName);
    Assert.Null(result.TargetBranch);
  }

  [Fact]
  public async Task UnknownRepo_ReturnsNull()
  {
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>())
      .Returns(new[] { SubWithRepoPath(Guid.NewGuid(), "hr-peoplebudget-worker", null) });

    var result = await Handler().Handle(new GetPrContextByRepoQuery("nao-existe"), CancellationToken.None);

    Assert.Null(result);
  }

  [Fact]
  public async Task EmptyRepoName_ReturnsNull()
  {
    var result = await Handler().Handle(new GetPrContextByRepoQuery("  "), CancellationToken.None);

    Assert.Null(result);
    await _subProjects.DidNotReceive().GetAllAsync(Arg.Any<CancellationToken>());
  }
}
