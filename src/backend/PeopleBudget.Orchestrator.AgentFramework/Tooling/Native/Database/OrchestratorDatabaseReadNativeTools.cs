using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Common;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;

public class OrchestratorDatabaseReadNativeTools : NativeToolSetBase
{
  private readonly IOrchestratorDatabaseReadService _databaseReadService;

  public OrchestratorDatabaseReadNativeTools(
    IOrchestratorDatabaseReadService databaseReadService,
    ProvidedAgentTools sink)
    : base(sink)
  {
    _databaseReadService = databaseReadService;
  }

  public Task<string> ListCollectionsAsync(CancellationToken ct = default)
  {
    return ExecuteAsync(
      "orchestrator_db_read_list_collections",
      "read",
      async () =>
      {
        var collections = await _databaseReadService.ListCollectionsAsync(ct);
        return new
        {
          operation = "list_collections",
          collections
        };
      });
  }

  public Task<string> FindAsync(
    string collection,
    string? filterJson = null,
    string? projectionJson = null,
    int limit = 20,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "orchestrator_db_read_find",
      "read",
      async () =>
      {
        var result = await _databaseReadService.FindAsync(collection, filterJson, projectionJson, limit, ct);
        return new
        {
          operation = "find",
          collection = result.Collection,
          count = result.Documents.Count,
          documents = result.Documents
        };
      });
  }

  public Task<string> CountAsync(
    string collection,
    string? filterJson = null,
    CancellationToken ct = default)
  {
    return ExecuteAsync(
      "orchestrator_db_read_count",
      "read",
      async () =>
      {
        var count = await _databaseReadService.CountAsync(collection, filterJson, ct);
        return new
        {
          operation = "count",
          collection,
          count
        };
      });
  }
}
