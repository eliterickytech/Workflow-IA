using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove as colecoes da lane de codigo do RAG, aposentada na RIC-253.
///
/// A lane indexava repositorios inteiros em chunks sintaticos (Roslyn para C#,
/// parser proprio para TypeScript) e nunca devolveu um resultado: o painel de
/// saude do indice reportava <c>totalChunks: 0</c> e <c>totalRepositories: 0</c>
/// em producao. Codigo de indexacao, recuperacao, telas e endpoints existiam
/// para alimentar uma lane vazia — e cada leitura de conhecimento pagava o
/// custo de consultar duas colecoes sem documento algum.
///
/// O <c>M001_Schema</c> ja nao cria essas colecoes; esta migration apaga o que
/// ficou nas bases que rodaram o schema anterior.
///
/// Idempotente: colecao ausente e ignorada. Sem <c>DownAsync</c> util — nao ha
/// dado a restaurar, e o indexador que preencheria as colecoes nao existe mais.
/// </summary>
public class M003_DropCodeKnowledge : IMigration
{
  public string Version => "1.2.0";
  public string Name => "Remove as colecoes da lane de codigo do RAG (RIC-253)";

  private static readonly string[] Collections =
  [
    "rag_code_knowledge_chunks",
    "rag_knowledge_repositories"
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;

    var existing = (await (await db.ListCollectionNamesAsync()).ToListAsync())
      .ToHashSet(StringComparer.Ordinal);

    foreach (var collection in Collections)
    {
      if (!existing.Contains(collection))
      {
        Console.WriteLine($"  [SKIP] colecao '{collection}' ja ausente.");
        continue;
      }

      var count = await db.GetCollection<BsonDocument>(collection)
        .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);

      await db.DropCollectionAsync(collection);
      Console.WriteLine($"  [DROP] colecao '{collection}' removida ({count} documento(s)).");
    }
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] a lane de codigo do RAG nao tem volta: o indexador foi removido.");
    return Task.CompletedTask;
  }
}
