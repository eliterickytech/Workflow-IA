namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Rastreador de issues (tracker) escolhido pelo usuario no wizard de
/// configuracao. Persistido como string no Mongo (nome do enum).</summary>
public enum ETrackerProvider
{
  Jira = 1,
  AzureDevOps = 2,
  Linear = 3
}
