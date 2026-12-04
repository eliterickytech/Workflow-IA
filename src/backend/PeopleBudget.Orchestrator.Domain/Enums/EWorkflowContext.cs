namespace PeopleBudget.Orchestrator.Domain.Enums;

public enum EWorkflowContext
{
  Backend = 1,
  Frontend = 2,
  Automation = 3,
  Refinement = 4,
  /// <summary>Workflow agnostico de contexto — basic/middle/sdd-simple
  /// servem qualquer combinacao de backend/frontend. Decisao do operador
  /// no momento da execucao via Activity.</summary>
  General = 5
}
