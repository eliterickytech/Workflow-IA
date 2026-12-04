using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Remove as colecoes das lanes de conhecimento REUTILIZAVEL do RAG: padrao de solucao
/// (<c>rag_solution_patterns</c>) e playbook (<c>rag_playbooks</c>).
///
/// <para>Diferente da lane de codigo aposentada pela <c>M003</c>, aqui nao havia defeito: o
/// <c>MemoryDistiller</c> rodava ao fim de cada execucao, promovia corretamente quando as
/// condicoes eram atendidas, e o <c>RagRetriever</c> consultava as duas lanes a cada busca. A
/// promocao exigia <c>Status == Completed</c> mais build e teste bem-sucedidos.</para>
///
/// <para>O que faltava era o gatilho. Medido em 10/09/2026, em 95 execucoes concluidas: ZERO
/// tinham acao <c>repository.build</c> ou <c>repository.test</c> com sucesso. As duas acoes
/// ocorriam - 20 de cada - e todas as 40 gravaram <c>status="Skipped"</c>. Nao era erro de
/// comparacao de texto, porque <c>"Success"</c> aparece em 76 outras acoes: a automacao de build
/// e teste simplesmente nunca executa. Logo a promocao nunca acontecia e as duas colecoes
/// ficaram vazias desde sempre, enquanto cada busca pagava para consulta-las.</para>
///
/// <para>O que se perde: a capacidade de promover padrao e playbook se a automacao de build e
/// teste for ligada no futuro. Foi decisao do operador, ciente disso. A lane EPISODICA
/// (<c>rag_execution_memories</c>) permanece - ela nao depende de promocao, e tem conteudo.</para>
///
/// <para>Idempotente: colecao ausente e ignorada.</para>
/// </summary>
public class M004_DropReusableKnowledgeLanes : IMigration
{
  public string Version => "1.3.0";
  public string Name => "Remove as lanes de conhecimento reutilizavel do RAG (RIC-257)";

  private static readonly string[] Collections =
  [
    "rag_solution_patterns",
    "rag_playbooks"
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
    Console.WriteLine(
      "  [SKIP] sem volta: o distiller que promovia padrao e playbook foi removido junto.");
    return Task.CompletedTask;
  }
}
