using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Automation;

// Utilitarios compartilhados pelos testes de Automation: cria diretorios temporarios
// isolados e monta ExecutionWorkspaceInfo sinteticos.
internal static class AutomationTestFixtures
{
  public static string NewTempDir()
  {
    var dir = Path.Combine(Path.GetTempPath(), "pb-infra-ut", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    return dir;
  }

  public static ExecutionWorkspaceInfo Workspace(
    string? repositoryPath = null,
    string? sourceRepositoryPath = null,
    string? root = null)
  {
    var r = root ?? NewTempDir();
    return new ExecutionWorkspaceInfo(
      r,
      sourceRepositoryPath ?? string.Empty,
      repositoryPath ?? string.Empty,
      "backend/TEST",
      Path.Combine(r, "artifacts"),
      Path.Combine(r, "logs"));
  }
}
