using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Workflows dinamicos: titulo, "quando usar" e fases do catalogo passam a sair do cadastro.
///
/// <para>Os tres campos eram textos digitados a parte (<c>catalogTitle</c>, <c>catalogUseWhen</c>,
/// <c>catalogPhases</c>). Envelheciam em silencio: o SDD ainda pedia spec, plan, tasks e progress
/// depois da M036, e o Basico Backend ainda dizia 5 etapas com 2 no grafo. Um workflow sem esse
/// texto sumia da lista da sessao e do PROJECT.md, como aconteceu com o Basico Frontend. Agora o
/// titulo e o nome, o "quando usar" e a descricao, e as fases sao os agentes do grafo. Os textos
/// antigos sao apagados aqui; nao havia versao deles no cadastro para restaurar.</para>
///
/// <para>A chave estavel (<c>catalogKey</c>) e gerada do nome quando ainda nao existe. Chave ja
/// gravada nao muda: hooks e skills citam <c>basic</c> e <c>sdd-simple</c>. Idempotente: so
/// apaga o que ainda existe e so gera chave onde falta.</para>
/// </summary>
public class M038_DynamicWorkflowCatalog : IMigration
{
  public string Version => "1.37.0";
  public string Name => "Workflows dinamicos: limpa os textos de catalogo digitados e gera a chave pelo nome";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var workflows = context.Database.GetCollection<BsonDocument>("workflows");
    var documents = await workflows.Find(Builders<BsonDocument>.Filter.Empty).ToListAsync();

    var cleaned = await workflows.UpdateManyAsync(
      Builders<BsonDocument>.Filter.Empty,
      Builders<BsonDocument>.Update
        .Unset("catalogTitle")
        .Unset("catalogUseWhen")
        .Unset("catalogPhases"));

    var taken = documents
      .Where(HasKey)
      .Select(d => d["catalogKey"].AsString)
      .ToHashSet(StringComparer.Ordinal);

    var keyed = 0;
    foreach (var document in documents.Where(d => !HasKey(d)))
    {
      var key = UniqueKey(Workflow.CatalogKeyFrom(document["name"].AsString), taken);
      taken.Add(key);
      await workflows.UpdateOneAsync(
        Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
        Builders<BsonDocument>.Update.Set("catalogKey", key));
      keyed++;
    }

    Console.WriteLine(
      $"  [OK] textos de catalogo digitados apagados em {cleaned.ModifiedCount} workflow(s); "
      + $"{keyed} chave(s) gerada(s) pelo nome.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: os textos digitados apagados nao sao restaurados; as chaves geradas ficam.");
    return Task.CompletedTask;
  }

  private static bool HasKey(BsonDocument document)
    => document.TryGetValue("catalogKey", out var value) && value.IsString && !string.IsNullOrWhiteSpace(value.AsString);

  private static string UniqueKey(string key, ISet<string> taken)
  {
    var candidate = key;
    for (var n = 2; taken.Contains(candidate); n++)
      candidate = $"{key}-{n}";
    return candidate;
  }
}
