namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>Contrato de dados da CLI no executor; nao pressupoe disco compartilhado ou object storage.</summary>
public sealed record CliExecutionTransfer(
  string ContextTransport,
  string CodeTransport,
  string ResultTransport,
  string ArtifactTransport,
  bool SharedFilesystem,
  IReadOnlyList<string> AuthorizedSkills)
{
  public static CliExecutionTransfer PortalSnapshot(IReadOnlyList<string> skills)
    => new("PortalSnapshotAndStdin", "ExecutorCheckout", "ExecutionRecordsWithDiffCommitAndTests",
      "ExecutorFilesWithExplicitReferences", false, skills);
}
