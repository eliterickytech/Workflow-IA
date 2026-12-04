using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Executions;

public class CodeReviewArtifactPathTests
{
  [Theory]
  [InlineData(null)]
  [InlineData("results/code-reviewer.review-report.md")]
  [InlineData("{Activity}/06-review.md")]
  public void CodeReviewerUsesTheStableIssueDirectoryRegardlessOfLegacyPath(string? declared)
  {
    var destination = Path.Combine("data", "workflowai", "out", "RIC-282");
    var workspace = new ExecutionWorkspaceInfo("root", "source", "repo", "branch", "temporary", "logs", destination);
    Assert.Equal(Path.Combine(destination, "code-review.md"), StepArtifactPath.Resolve(workspace, declared, "RIC-282", "CodeReviewer"));
  }

  [Fact]
  public void CodeReviewerCannotSilentlyFallBackToAnEphemeralDirectory()
  {
    var workspace = new ExecutionWorkspaceInfo("root", "source", "repo", "branch", "temporary", "logs");
    Assert.Null(StepArtifactPath.Resolve(workspace, "report.md", "RIC-282", "CodeReviewer"));
    Assert.Null(StepArtifactPath.Resolve(null, null, "RIC-282", "CodeReviewer"));
  }

  [Theory]
  [InlineData("ExpertDeveloper")]
  [InlineData("FrontendSpecialist")]
  public void OtherRolesKeepTheirDeclaredOutputPath(string role)
  {
    var workspace = new ExecutionWorkspaceInfo("root", "source", "repo", "branch", "temporary", "logs");
    Assert.Equal(Path.Combine("temporary", "RIC-282/implementation.md"), StepArtifactPath.Resolve(workspace, "{Activity}/implementation.md", "RIC-282", role));
    Assert.Null(StepArtifactPath.Resolve(workspace, null, "RIC-282", role));
  }
}
