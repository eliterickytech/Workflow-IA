using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;

public class OrchestratorDatabaseReadNativeToolFactory : IOrchestratorDatabaseReadNativeToolFactory
{
  private readonly IOrchestratorDatabaseReadService _databaseReadService;

  public OrchestratorDatabaseReadNativeToolFactory(IOrchestratorDatabaseReadService databaseReadService)
  {
    _databaseReadService = databaseReadService;
  }

  public OrchestratorDatabaseReadNativeTools Create(ProvidedAgentTools sink)
    => new(_databaseReadService, sink);
}
