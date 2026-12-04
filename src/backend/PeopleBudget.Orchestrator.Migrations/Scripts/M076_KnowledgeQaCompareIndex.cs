using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Indices do comparativo Vetorial x BM25 do "Pergunte para IA".
///
/// <para>Indice <c>knowledge_qa_messages (projectId, mode, userId)</c> para o placar do comparativo
/// Vetorial x BM25 do "Pergunte para IA". O <c>GET /api/ask-ai/compare/summary</c> agrega as
/// trocas <c>compare</c> do projeto ativo duas vezes: so do usuario (os tres campos) e do
/// projeto inteiro (prefixo <c>projectId, mode</c>). O mesmo indice atende os dois recortes;
/// sem ele, cada abertura da tela varreria a colecao inteira. Idempotente: criar um indice
/// que ja existe com a mesma definicao nao faz nada.</para>
///
/// <para>Indice <c>rag_eval_compare_runs (runAt desc)</c> para o
/// <c>GET /api/ask-ai/compare/golden-set/latest</c>, que le a rodada mais recente do
/// comparativo no conjunto de referencia (colecao propria, criada vazia aqui).</para>
/// </summary>
public class M076_KnowledgeQaCompareIndex : IMigration
{
  private const string Collection = "knowledge_qa_messages";
  private const string IndexName = "ix_knowledge_qa_messages_project_mode_user";
  private const string RunsCollection = "rag_eval_compare_runs";
  private const string RunsIndexName = "ix_rag_eval_compare_runs_run_at";

  /// <inheritdoc />
  public string Version => "1.75.0";

  /// <inheritdoc />
  public string Name => "Pergunte para IA: indices do comparativo Vetorial x BM25 (placar e conjunto de referencia)";

  /// <inheritdoc />
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var messages = context.Database.GetCollection<BsonDocument>(Collection);
    await messages.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("projectId").Ascending("mode").Ascending("userId"),
      new CreateIndexOptions { Name = IndexName }));
    Console.WriteLine($"  [OK] indice {IndexName} criado em {Collection}.");

    var runs = context.Database.GetCollection<BsonDocument>(RunsCollection);
    await runs.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Descending("runAt"),
      new CreateIndexOptions { Name = RunsIndexName }));
    Console.WriteLine($"  [OK] indice {RunsIndexName} criado em {RunsCollection}.");
  }

  /// <inheritdoc />
  public async Task DownAsync(IMongoMigrationContext context)
  {
    await DropIfExistsAsync(context.Database.GetCollection<BsonDocument>(Collection), IndexName);
    await DropIfExistsAsync(context.Database.GetCollection<BsonDocument>(RunsCollection), RunsIndexName);
  }

  private static async Task DropIfExistsAsync(IMongoCollection<BsonDocument> collection, string indexName)
  {
    using var cursor = await collection.Indexes.ListAsync();
    var names = (await cursor.ToListAsync()).Select(i => i["name"].AsString);
    if (names.Contains(indexName))
      await collection.Indexes.DropOneAsync(indexName);
  }
}
