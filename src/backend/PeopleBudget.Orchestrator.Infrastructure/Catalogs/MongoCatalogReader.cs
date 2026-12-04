using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Catalogs;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Infrastructure.Catalogs;

/// <summary>Le as collections de catalogo direto via IMongoDatabase, sem
/// aggregate intermediario (sao tabelas de lookup puras).</summary>
public class MongoCatalogReader : ICatalogReader
{
  private readonly IMongoDatabase _db;

  public MongoCatalogReader(IMongoDatabase db) => _db = db;

  public Task<IReadOnlyList<CatalogItemDto>> ListExecutionStatusesAsync(CancellationToken ct = default)
    => ListSortedByOrderAsync("execution_statuses", ct);

  private async Task<IReadOnlyList<CatalogItemDto>> ListSortedByOrderAsync(string collection, CancellationToken ct)
  {
    var col = _db.GetCollection<BsonDocument>(collection);
    var docs = await col.Find(FilterDefinition<BsonDocument>.Empty)
      .Sort(Builders<BsonDocument>.Sort.Ascending("order"))
      .ToListAsync(ct);
    return docs.Select(MapToDto).ToList();
  }

  private static CatalogItemDto MapToDto(BsonDocument d)
  {
    var idBin = d["_id"].AsBsonBinaryData;
    var idGuid = new Guid(idBin.Bytes);
    return new CatalogItemDto(
      idGuid.ToString(),
      d.GetValue("code", BsonString.Empty).AsString,
      d.GetValue("name", BsonString.Empty).AsString,
      d.GetValue("description", BsonString.Empty).AsString,
      d.GetValue("order", BsonInt32.Create(0)).AsInt32,
      d.GetValue("color", BsonString.Empty).AsString,
      d.GetValue("enumValue", BsonString.Empty).AsString);
  }
}
