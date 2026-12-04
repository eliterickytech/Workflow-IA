using PeopleBudget.Orchestrator.Application.Interfaces.Data;
namespace PeopleBudget.Orchestrator.Application.Models.Data;

public sealed record OrchestratorDatabaseFindResult(
  string Collection,
  IReadOnlyList<string> Documents);
