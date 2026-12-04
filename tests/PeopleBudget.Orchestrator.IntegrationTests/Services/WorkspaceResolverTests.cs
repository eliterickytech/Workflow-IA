using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.IntegrationTests.Services;

public class WorkspaceResolverTests
{
  [Fact]
  public void ExecutionWorkspaceInfo_ShouldExposeMaterializedRepositoryPaths()
  {
    // Paths sinteticos: este teste valida apenas que getters expoem os valores
    // recebidos no construtor. Nao acessa filesystem nem depende de paths reais.
    const string sourceRepo = @"C:\fake\source-repository";

    var workspace = new ExecutionWorkspaceInfo(
      @"C:\pb-exec\12345678",
      sourceRepo,
      @"C:\pb-exec\12345678\repository",
      "backend/DRHINOVORC-TEST",
      @"C:\pb-exec\12345678\artifacts",
      @"C:\pb-exec\12345678\logs");

    Assert.Equal(sourceRepo, workspace.SourceRepositoryPath);
    Assert.Equal("backend/DRHINOVORC-TEST", workspace.WorkingBranch);
    Assert.EndsWith("artifacts", workspace.ArtifactsPath);
  }
}
