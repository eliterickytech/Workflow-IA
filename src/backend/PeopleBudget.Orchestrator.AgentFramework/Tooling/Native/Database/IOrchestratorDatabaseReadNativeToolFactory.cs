namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;

public interface IOrchestratorDatabaseReadNativeToolFactory
{
  OrchestratorDatabaseReadNativeTools Create(ProvidedAgentTools sink);
}
