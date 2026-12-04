using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.KnowledgeQa;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

/// <summary>Historico do "Pergunte para IA" na collection `knowledge_qa_messages`.</summary>
public class MongoKnowledgeQaMessageRepository : IKnowledgeQaMessageRepository
{
  private readonly IMongoCollection<KnowledgeQaMessage> _collection;

  public MongoKnowledgeQaMessageRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<KnowledgeQaMessage>("knowledge_qa_messages");
  }

  /// <summary>
  /// Busca os mais RECENTES e devolve em ordem cronologica.
  ///
  /// A ordem dupla e proposital: ordenar decrescente e o unico jeito de o `limit`
  /// pegar as ultimas conversas em vez das primeiras, mas a tela le de cima para
  /// baixo, entao a lista volta invertida.
  /// </summary>
  public async Task<IReadOnlyList<KnowledgeQaMessage>> ListByUserAsync(
    Guid userId,
    Guid? projectId,
    int limit = 50,
    CancellationToken ct = default)
  {
    var filter = Builders<KnowledgeQaMessage>.Filter.Eq(m => m.UserId, userId);

    if (projectId is { } project)
      filter &= Builders<KnowledgeQaMessage>.Filter.Eq(m => m.ProjectId, project);

    var recent = await _collection
      .Find(filter)
      .SortByDescending(m => m.CreatedAt)
      .Limit(Math.Clamp(limit, 1, 200))
      .ToListAsync(ct);

    recent.Reverse();
    return recent;
  }

  public async Task<KnowledgeQaMessage?> GetByIdAsync(KnowledgeQaMessageId id, CancellationToken ct = default)
    => await _collection.Find(Builders<KnowledgeQaMessage>.Filter.Eq(m => m.Id, id)).FirstOrDefaultAsync(ct);

  public Task AddAsync(KnowledgeQaMessage message, CancellationToken ct = default)
    => _collection.InsertOneAsync(message, cancellationToken: ct);

  public Task DeleteAsync(KnowledgeQaMessageId id, CancellationToken ct = default)
    => _collection.DeleteOneAsync(Builders<KnowledgeQaMessage>.Filter.Eq(m => m.Id, id), ct);

  public Task SaveComparisonVoteAsync(KnowledgeQaMessage message, CancellationToken ct = default)
    => _collection.UpdateOneAsync(
      Builders<KnowledgeQaMessage>.Filter.Eq(m => m.Id, message.Id),
      Builders<KnowledgeQaMessage>.Update
        .Set(m => m.Comparison!.Vote, message.Comparison?.Vote)
        .Set(m => m.Comparison!.VotedAt, message.Comparison?.VotedAt),
      cancellationToken: ct);

  /// <summary>
  /// Placar agregado no banco: um <c>$group</c> por voto (nulo = comparativo ainda sem voto)
  /// sobre as trocas <c>compare</c> do projeto. Usa o indice
  /// <c>ix_knowledge_qa_messages_project_mode_user</c> (M076), que cobre o recorte do projeto
  /// e o do usuario pelo mesmo prefixo. Os tempos somam so os lados que rodaram: um lado
  /// <c>indisponivel</c> leva ~0 ms e puxaria a media para baixo.
  /// </summary>
  public async Task<KnowledgeQaComparisonStats> GetComparisonStatsAsync(
    Guid? projectId,
    Guid? userId,
    CancellationToken ct = default)
  {
    var builder = Builders<KnowledgeQaMessage>.Filter;
    var filter = builder.Eq(m => m.ProjectId, projectId) & builder.Eq(m => m.Mode, "compare");
    if (userId is { } user)
      filter &= builder.Eq(m => m.UserId, user);

    var group = new BsonDocument
    {
      { "_id", "$comparison.vote" },
      { "count", new BsonDocument("$sum", 1) },
      { "vectorMs", SumWhenRan("vector") },
      { "vectorRuns", CountWhenRan("vector") },
      { "bm25Ms", SumWhenRan("bm25") },
      { "bm25Runs", CountWhenRan("bm25") },
    };

    var rows = await _collection.Aggregate()
      .Match(filter)
      .Group(group)
      .ToListAsync(ct);

    if (rows.Count == 0)
      return KnowledgeQaComparisonStats.Empty;

    int CountOf(string winner) => rows
      .Where(r => r["_id"].IsString && r["_id"].AsString == winner)
      .Sum(r => r["count"].ToInt32());

    var total = rows.Sum(r => r["count"].ToInt32());
    var voted = rows.Where(r => r["_id"].IsString).Sum(r => r["count"].ToInt32());
    var vectorRuns = rows.Sum(r => r["vectorRuns"].ToInt32());
    var bm25Runs = rows.Sum(r => r["bm25Runs"].ToInt32());

    return new KnowledgeQaComparisonStats(
      total,
      voted,
      CountOf(KnowledgeQaComparison.WinnerVector),
      CountOf(KnowledgeQaComparison.WinnerBm25),
      CountOf(KnowledgeQaComparison.WinnerTie),
      CountOf(KnowledgeQaComparison.WinnerNone),
      vectorRuns == 0 ? null : rows.Sum(r => r["vectorMs"].ToDouble()) / vectorRuns,
      bm25Runs == 0 ? null : rows.Sum(r => r["bm25Ms"].ToDouble()) / bm25Runs);
  }

  /// <summary>Condicao "o lado rodou": status diferente de <c>indisponivel</c>.</summary>
  private static BsonDocument SideRan(string side)
    => new("$ne", new BsonArray { $"$comparison.{side}.status", KnowledgeQaComparisonSide.StatusUnavailable });

  private static BsonDocument SumWhenRan(string side)
    => new("$sum", new BsonDocument("$cond", new BsonArray
    {
      SideRan(side), new BsonDocument("$ifNull", new BsonArray { $"$comparison.{side}.elapsedMs", 0 }), 0
    }));

  private static BsonDocument CountWhenRan(string side)
    => new("$sum", new BsonDocument("$cond", new BsonArray { SideRan(side), 1, 0 }));
}
