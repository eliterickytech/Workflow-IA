using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.API.Controllers.ToolServers;

/// <summary>
/// Tool server INTERNO de leitura da base do PRODUTO (RIC-229, Fase D), consumido pelo
/// <c>orchestrator</c>.
///
/// Separado do <see cref="InternalDatabaseToolsController"/> de proposito: aquele le o
/// banco do ORQUESTRADOR e este le o do produto. Escopos, listas de permissao e riscos
/// diferentes — juntar os dois num controller so faria uma mudanca de politica de um
/// alcancar o outro sem querer.
///
/// <para><c>[AllowAnonymous]</c> e deliberado — nao ha usuario no processo chamador — e
/// o acesso e cercado pelo <see cref="LocalhostOnlyAttribute"/>: fora do loopback, 403.
/// A whitelist de database continua sendo a barreira real, e ela vive no servico.</para>
/// </summary>
[AllowAnonymous]
[LocalhostOnly]
[ApiController]
[Route("api/toolservers/product-database")]
public class InternalProductDatabaseToolsController : ControllerBase
{
  private static readonly string[] ToolNames = ["product_db_read"];

  private readonly IProductDatabaseReadService _productRead;

  public InternalProductDatabaseToolsController(IProductDatabaseReadService productRead)
    => _productRead = productRead;

  [HttpGet("tools")]
  public ActionResult<IReadOnlyList<string>> ListTools() => Ok(ToolNames);

  /// <summary>
  /// Uma rota para todas as operacoes de leitura. O que decide o que roda e o campo
  /// <c>operation</c>; operacao desconhecida e 400, nunca uma tentativa de adivinhar.
  /// </summary>
  [HttpPost("tools/product_db_read")]
  public async Task<IActionResult> Invoke(
    [FromBody] ProductDatabaseToolRequest request,
    CancellationToken ct)
  {
    var operation = request.Operation?.Trim().ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(operation))
      return BadRequest(new { error = "Operation is required." });

    try
    {
      return operation switch
      {
        "list_collections" => Ok(await ListCollectionsAsync(request, ct)),
        "find" => Ok(await FindAsync(request, ct)),
        "count" => Ok(await CountAsync(request, ct)),
        "aggregate" => Ok(await AggregateAsync(request, ct)),
        "explain" => Ok(await ExplainAsync(request, ct)),
        "indexes" => Ok(await IndexesAsync(request, ct)),
        "stats" => Ok(await StatsAsync(request, ct)),
        _ => BadRequest(new { error = $"Unsupported product_db_read operation '{request.Operation}'." })
      };
    }
    catch (ArgumentException exception)
    {
      return BadRequest(new { error = exception.Message });
    }
  }

  private async Task<object> ListCollectionsAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.ListCollectionsAsync(request.Database, ct);
    return new
    {
      operation = "list_collections",
      database = result.Query.Database,
      count = result.Collections.Count,
      collections = result.Collections,
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> FindAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.FindAsync(
      request.Collection ?? string.Empty, request.Database, request.FilterJson,
      request.ProjectionJson, request.SortJson, request.Limit, ct);

    return new
    {
      operation = "find",
      database = result.Query.Database,
      collection = result.Collection,
      count = result.Documents.Count,
      documents = result.Documents,
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> CountAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.CountAsync(
      request.Collection ?? string.Empty, request.Database, request.FilterJson, ct);

    return new
    {
      operation = "count",
      database = result.Query.Database,
      collection = result.Collection,
      count = result.Count,
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> AggregateAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.AggregateAsync(
      request.Collection ?? string.Empty, request.PipelineJson ?? string.Empty,
      request.Database, request.Limit, ct);

    return new
    {
      operation = "aggregate",
      database = result.Query.Database,
      collection = result.Collection,
      count = result.Documents.Count,
      documents = result.Documents,
      pipelineJson = result.Query.PipelineJson,
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> ExplainAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.ExplainAsync(
      request.Collection ?? string.Empty, request.Database, request.FilterJson, request.SortJson, ct);

    return new
    {
      operation = "explain",
      database = result.Query.Database,
      collection = result.Collection,
      stage = result.Stage,
      indexName = result.IndexName,
      documentsExamined = result.DocumentsExamined,
      documentsReturned = result.DocumentsReturned,
      elapsedMs = result.ElapsedMs,
      suggestsMissingIndex = result.SuggestsMissingIndex,
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> IndexesAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.GetIndexesAsync(request.Collection ?? string.Empty, request.Database, ct);

    return new
    {
      operation = "indexes",
      database = result.Query.Database,
      collection = result.Collection,
      count = result.Indexes.Count,
      indexes = result.Indexes.Select(index => new
      {
        index.Name,
        keys = index.KeysJson,
        index.IsUnique,
        index.Accesses,
        unused = index.Accesses == 0
      }),
      mongoShell = result.Query.ToMongoShell()
    };
  }

  private async Task<object> StatsAsync(ProductDatabaseToolRequest request, CancellationToken ct)
  {
    var result = await _productRead.GetStatsAsync(request.Collection ?? string.Empty, request.Database, ct);

    return new
    {
      operation = "stats",
      database = result.Query.Database,
      collection = result.Collection,
      documentCount = result.DocumentCount,
      storageSizeBytes = result.StorageSizeBytes,
      totalIndexSizeBytes = result.TotalIndexSizeBytes,
      indexCount = result.IndexCount,
      mongoShell = result.Query.ToMongoShell()
    };
  }
}

/// <summary>Corpo unico das operacoes de leitura do produto. Campos nao usados pela
/// operacao pedida sao ignorados.</summary>
public record ProductDatabaseToolRequest(
  string Operation,
  string? Collection = null,
  string? Database = null,
  string? FilterJson = null,
  string? ProjectionJson = null,
  string? SortJson = null,
  string? PipelineJson = null,
  int? Limit = null);
