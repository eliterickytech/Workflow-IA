using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.API.Controllers.ToolServers;

/// <summary>Tool server INTERNO de leitura do banco, consumido por clientes MCP
/// locais (config aponta http://localhost:6678). <c>[AllowAnonymous]</c> e
/// deliberado — nao ha usuario no processo chamador — e o acesso e cercado pelo
/// <see cref="LocalhostOnlyAttribute"/> (RIC-188): fora do loopback, 403.</summary>
[AllowAnonymous]
[LocalhostOnly]
[ApiController]
[Route("api/toolservers/database")]
public class InternalDatabaseToolsController : ControllerBase
{
  private static readonly string[] ToolNames = ["orchestrator_db_read"];
  private readonly IOrchestratorDatabaseReadService _databaseReadService;

  public InternalDatabaseToolsController(IOrchestratorDatabaseReadService databaseReadService)
  {
    _databaseReadService = databaseReadService;
  }

  [HttpGet("tools")]
  public ActionResult<IReadOnlyList<string>> ListTools() => Ok(ToolNames);

  [HttpPost("tools/orchestrator_db_read")]
  public async Task<IActionResult> Invoke([FromBody] DatabaseReadToolRequest request)
  {
    var operation = request.Operation?.Trim().ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(operation))
      return BadRequest(new { error = "Operation is required." });

    return operation switch
    {
      "list_collections" => Ok(await ListCollectionsAsync()),
      "find" => Ok(await FindAsync(request)),
      "count" => Ok(await CountAsync(request)),
      _ => BadRequest(new { error = $"Unsupported orchestrator_db_read operation '{request.Operation}'." })
    };
  }

  private Task<object> ListCollectionsAsync()
  {
    return ExecuteAsync(async () =>
    {
      var names = await _databaseReadService.ListCollectionsAsync();
      return new
      {
        operation = "list_collections",
        collections = names
      };
    });
  }

  private async Task<object> FindAsync(DatabaseReadToolRequest request)
  {
    var result = await _databaseReadService.FindAsync(
      request.Collection ?? string.Empty,
      request.FilterJson,
      request.ProjectionJson,
      request.Limit);

    return new
    {
      operation = "find",
      collection = result.Collection,
      count = result.Documents.Count,
      documents = result.Documents
    };
  }

  private async Task<object> CountAsync(DatabaseReadToolRequest request)
  {
    var collectionName = request.Collection ?? string.Empty;
    var count = await _databaseReadService.CountAsync(collectionName, request.FilterJson);

    return new
    {
      operation = "count",
      collection = collectionName,
      count
    };
  }

  private static async Task<object> ExecuteAsync(Func<Task<object>> action) => await action();
}

public record DatabaseReadToolRequest(
  string Operation,
  string? Collection = null,
  string? FilterJson = null,
  string? ProjectionJson = null,
  int? Limit = null);
