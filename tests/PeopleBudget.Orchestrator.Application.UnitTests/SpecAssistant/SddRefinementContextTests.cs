using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.SpecRefinement;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.SpecAssistant;

public class SddRefinementContextTests
{
  [Theory]
  [InlineData(79, false)]
  [InlineData(80, true)]
  [InlineData(100, true)]
  public async Task UsesPersistedPortalCertaintyWithInclusiveEightyThreshold(int certainty, bool reuse)
  {
    var repo = Substitute.For<ISpecRefinementRepository>();
    var project = Guid.NewGuid();
    var document = new SpecRefinement { ProjectId = project, IssueKey = "DRH-808", Certainty = certainty, Artifact = "Criterios e cenarios" };
    repo.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Business, Arg.Any<CancellationToken>()).Returns(document);
    var result = await new SddRefinementContext(repo).LoadAsync(project, "DRH-808", default);
    Assert.Same(document, result);
    Assert.Equal(reuse, result!.Certainty >= SddRefinementContext.MinimumCertainty);
    await repo.DidNotReceive().GetByIssueAsync(Arg.Any<string>(), Arg.Any<ESpecRefinementMode>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DoesNotUseEmptyInactiveOrOtherProjectDocument_AndNeverMixesOlderHighScoreWithNewerText()
  {
    var repo = Substitute.For<ISpecRefinementRepository>();
    var project = Guid.NewGuid();
    var current = new SpecRefinement { ProjectId = project, IssueKey = "DRH-808", Certainty = 60, Artifact = "Nova demanda", UpdatedAt = DateTime.UtcNow };
    repo.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Business, Arg.Any<CancellationToken>()).Returns(current);
    repo.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Technical, Arg.Any<CancellationToken>())
      .Returns(new SpecRefinement { ProjectId = project, IssueKey = "DRH-808", Certainty = 100, Artifact = "Antiga", UpdatedAt = current.UpdatedAt.AddDays(-1) });
    Assert.Same(current, await new SddRefinementContext(repo).LoadAsync(project, "DRH-808", default));
    current.Artifact = "";
    current.ProjectId = Guid.NewGuid();
    repo.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Technical, Arg.Any<CancellationToken>()).Returns((SpecRefinement?)null);
    Assert.Null(await new SddRefinementContext(repo).LoadAsync(project, "DRH-808", default));
    Assert.Null(await new SddRefinementContext(repo).LoadAsync(null, "DRH-808", default));
  }
}
