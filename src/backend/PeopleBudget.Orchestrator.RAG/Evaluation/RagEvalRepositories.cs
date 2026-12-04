using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.RAG.Evaluation;

/// <summary>Read/write access to the golden-set questions (rag_eval_questions).</summary>
public interface IRagEvalQuestionRepository
{
  /// <summary>Lists the active questions ordered by category.</summary>
  /// <param name="ct">Cancellation token.</param>
  Task<IReadOnlyList<RagEvalQuestionDocument>> ListActiveAsync(CancellationToken ct = default);
}

/// <summary>Read/write access to the evaluation runs (rag_eval_runs).</summary>
public interface IRagEvalRunRepository
{
  /// <summary>Returns the most recent persisted run, or null.</summary>
  /// <param name="ct">Cancellation token.</param>
  Task<RagEvalRunDocument?> GetLatestAsync(CancellationToken ct = default);

  /// <summary>Persists a new evaluation run.</summary>
  /// <param name="run">The run document.</param>
  /// <param name="ct">Cancellation token.</param>
  Task AddAsync(RagEvalRunDocument run, CancellationToken ct = default);
}

/// <summary>Golden-set questions in `rag_eval_questions`.</summary>
public class MongoRagEvalQuestionRepository : IRagEvalQuestionRepository
{
  private readonly IMongoCollection<RagEvalQuestionDocument> _collection;

  public MongoRagEvalQuestionRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<RagEvalQuestionDocument>("rag_eval_questions");
  }

  public async Task<IReadOnlyList<RagEvalQuestionDocument>> ListActiveAsync(CancellationToken ct = default)
    => await _collection
      .Find(x => x.Active)
      .SortBy(x => x.Category)
      .ToListAsync(ct);
}

/// <summary>Evaluation runs in `rag_eval_runs`.</summary>
public class MongoRagEvalRunRepository : IRagEvalRunRepository
{
  private readonly IMongoCollection<RagEvalRunDocument> _collection;

  public MongoRagEvalRunRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<RagEvalRunDocument>("rag_eval_runs");
  }

  public Task<RagEvalRunDocument?> GetLatestAsync(CancellationToken ct = default)
    => _collection
      .Find(FilterDefinition<RagEvalRunDocument>.Empty)
      .SortByDescending(x => x.RunAt)
      .FirstOrDefaultAsync(ct)!;

  public Task AddAsync(RagEvalRunDocument run, CancellationToken ct = default)
    => _collection.InsertOneAsync(run, cancellationToken: ct);
}

/// <summary>Rodadas do comparativo Vetorial x BM25 (<c>rag_eval_compare_runs</c>).</summary>
public interface IRagEvalCompareRunRepository
{
  /// <summary>Rodada mais recente, ou null.</summary>
  /// <param name="ct">Cancellation token.</param>
  Task<RagEvalCompareRunDocument?> GetLatestAsync(CancellationToken ct = default);

  /// <summary>Grava uma rodada.</summary>
  /// <param name="run">A rodada.</param>
  /// <param name="ct">Cancellation token.</param>
  Task AddAsync(RagEvalCompareRunDocument run, CancellationToken ct = default);
}

/// <summary>Rodadas do comparativo em `rag_eval_compare_runs`; a mais recente sai pelo indice de
/// <c>runAt</c> criado na M076.</summary>
public class MongoRagEvalCompareRunRepository : IRagEvalCompareRunRepository
{
  private readonly IMongoCollection<RagEvalCompareRunDocument> _collection;

  public MongoRagEvalCompareRunRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<RagEvalCompareRunDocument>("rag_eval_compare_runs");
  }

  public Task<RagEvalCompareRunDocument?> GetLatestAsync(CancellationToken ct = default)
    => _collection
      .Find(FilterDefinition<RagEvalCompareRunDocument>.Empty)
      .SortByDescending(x => x.RunAt)
      .FirstOrDefaultAsync(ct)!;

  public Task AddAsync(RagEvalCompareRunDocument run, CancellationToken ct = default)
    => _collection.InsertOneAsync(run, cancellationToken: ct);
}
