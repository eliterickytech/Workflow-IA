namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Repositorio git (SCM) escolhido pelo usuario no wizard de
/// configuracao. Persistido como string no Mongo (nome do enum). Nota:
/// AzureDevOps aparece tambem em <see cref="ETrackerProvider"/> (Boards = tracker;
/// Repos = git).</summary>
public enum ERepositoryProvider
{
  Bitbucket = 1,
  GitHub = 2,
  AzureDevOps = 3,
  GitLab = 4
}
