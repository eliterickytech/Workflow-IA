using MongoDB.Bson;
using MongoDB.Driver;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Diagnostics;

/// <summary>
/// Log de consultas em rag_query_logs — alimenta os KPIs da Saude do Indice
/// (Uso do Indice, Hit Rate, Top documentos). Insert fire-and-forget em
/// Task.Run: NUNCA lanca nem atrasa a busca. Indice ts desc garantido no ctor
/// (idempotente).
/// </summary>
public class MongoRagQueryLogger : IRagQueryLogger
{
  private readonly IMongoCollection<BsonDocument> _logs;
  private readonly ILogger<MongoRagQueryLogger> _logger;
  private readonly IRagUserContext? _context;
  private static bool _indexEnsured;

  public MongoRagQueryLogger(IMongoDatabase database, ILogger<MongoRagQueryLogger> logger, IRagUserContext? context = null)
  {
    _logs = database.GetCollection<BsonDocument>("rag_query_logs");
    _logger = logger;
    _context = context;
    EnsureIndex();
  }

  public void Log(string origin, string query, IReadOnlyList<(string Source, double Score)> results)
  {
    try
    {
      var doc = new BsonDocument
      {
        ["_id"] = new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy),
        ["ts"] = DateTime.UtcNow,
        ["origin"] = origin,
        ["projectId"] = _context?.ProjectId?.ToString() is { } projectId ? new BsonString(projectId) : BsonNull.Value,
        ["query"] = query.Length > 300 ? query[..300] : query,
        ["resultCount"] = results.Count,
        ["topScore"] = results.Count > 0 ? results.Max(r => r.Score) : BsonNull.Value,
        ["sources"] = new BsonArray(results.Take(10).Select(r => r.Source)),
      };

      _ = Task.Run(async () =>
      {
        try { await _logs.InsertOneAsync(doc); }
        catch (Exception ex) { _logger.LogDebug(ex, "rag_query_logs: insert falhou (ignorado)."); }
      });
    }
    catch (Exception ex)
    {
      _logger.LogDebug(ex, "rag_query_logs: log falhou (ignorado).");
    }
  }

  private void EnsureIndex()
  {
    if (_indexEnsured) return;
    _indexEnsured = true;
    _ = Task.Run(async () =>
    {
      try
      {
        await _logs.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
          Builders<BsonDocument>.IndexKeys.Descending("ts")));
      }
      catch (Exception ex)
      {
        _logger.LogDebug(ex, "rag_query_logs: criacao de indice falhou (ignorado).");
      }
    });
  }
}
