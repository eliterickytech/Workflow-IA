using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Efetividade dos hooks por projeto: <c>hook_events</c> ganha <c>projectId</c>.
///
/// O evento era gravado sem projeto, e a tela de efetividade somava os hooks de todos os produtos
/// num total so, que nao diz nada sobre nenhum deles. Daqui em diante a API grava o projeto em
/// cada evento (o da execucao, ou o projeto ativo do token da sessao). Esta migration atribui o
/// historico pelo que da para provar: o projeto da execucao, quando o evento tem uma; senao, o
/// projeto do usuario que o disparou, quando ele tem um vinculo ativo so. Evento sem nenhum dos
/// dois fica sem projeto e sai da tela, em vez de ser chutado para um produto.
///
/// Cria tambem o indice (projectId, createdAt) que a consulta da tela usa. Idempotente: so
/// atribui evento ainda sem projeto.
/// </summary>
public class M026_HookEventsPerProject : IMigration
{
  public string Version => "1.25.0";
  public string Name => "Hooks: projeto em cada hook-event e historico atribuido pela execucao ou pelo usuario";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var events = db.GetCollection<BsonDocument>("hook_events");

    await events.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
      Builders<BsonDocument>.IndexKeys.Ascending("projectId").Descending("createdAt"),
      new CreateIndexOptions { Name = "ix_hook_events_project_created" }));

    var withoutProject = Builders<BsonDocument>.Filter.Or(
      Builders<BsonDocument>.Filter.Exists("projectId", false),
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value));
    var pending = await events.Find(withoutProject)
      .Project(Builders<BsonDocument>.Projection.Include("_id").Include("executionId").Include("actorUserId"))
      .ToListAsync();
    if (pending.Count == 0)
    {
      Console.WriteLine("  [SKIP] nenhum hook-event sem projeto.");
      return;
    }

    var byExecution = await ProjectByExecutionAsync(db, pending);
    var byActor = await SingleProjectByActorAsync(db, pending);

    var assignments = new Dictionary<BsonValue, List<BsonValue>>();
    var unresolved = 0;
    foreach (var ev in pending)
    {
      var project = Text(ev, "executionId") is { } execution && byExecution.TryGetValue(execution, out var fromExecution)
        ? fromExecution
        : Text(ev, "actorUserId") is { } actor && byActor.TryGetValue(actor, out var fromActor)
          ? fromActor
          : null;

      if (project is null)
      {
        unresolved++;
        continue;
      }

      if (!assignments.TryGetValue(project, out var ids))
        assignments[project] = ids = [];
      ids.Add(ev["_id"]);
    }

    foreach (var (project, ids) in assignments)
      await events.UpdateManyAsync(
        Builders<BsonDocument>.Filter.In("_id", ids),
        Builders<BsonDocument>.Update.Set("projectId", project));

    Console.WriteLine(
      $"  [OK] {pending.Count - unresolved} de {pending.Count} hook-event(s) atribuido(s) a projeto; "
      + $"{unresolved} sem execucao nem usuario de projeto unico ficaram sem projeto.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var events = context.Database.GetCollection<BsonDocument>("hook_events");
    await events.Indexes.DropOneAsync("ix_hook_events_project_created");
    Console.WriteLine("  [OK] indice removido; o projectId dos eventos e mantido (e dado, nao estrutura).");
  }

  /// <summary>Projeto de cada execucao citada pelos eventos, pela chave em texto do evento.</summary>
  private static async Task<Dictionary<string, BsonValue>> ProjectByExecutionAsync(IMongoDatabase db, List<BsonDocument> pending)
  {
    var ids = pending
      .Select(ev => Text(ev, "executionId"))
      .Where(id => id is not null && Guid.TryParse(id, out _))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .Select(id => (BsonValue)new BsonBinaryData(Guid.Parse(id!), GuidRepresentation.CSharpLegacy))
      .ToList();

    var result = new Dictionary<string, BsonValue>(StringComparer.OrdinalIgnoreCase);
    if (ids.Count == 0)
      return result;

    var executions = await db.GetCollection<BsonDocument>("executions")
      .Find(Builders<BsonDocument>.Filter.In("_id", ids))
      .Project(Builders<BsonDocument>.Projection.Include("_id").Include("projectId"))
      .ToListAsync();

    foreach (var execution in executions)
      if (execution.TryGetValue("projectId", out var project) && !project.IsBsonNull)
        result[IdText(execution["_id"])] = project;

    return result;
  }

  /// <summary>Projeto do usuario que disparou o evento, so quando ele tem UM vinculo ativo: com mais
  /// de um, nao ha como saber em qual projeto o hook rodou.</summary>
  private static async Task<Dictionary<string, BsonValue>> SingleProjectByActorAsync(IMongoDatabase db, List<BsonDocument> pending)
  {
    var ids = pending
      .Select(ev => Text(ev, "actorUserId"))
      .Where(id => id is not null && Guid.TryParse(id, out _))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .Select(id => (BsonValue)new BsonBinaryData(Guid.Parse(id!), GuidRepresentation.CSharpLegacy))
      .ToList();

    var result = new Dictionary<string, BsonValue>(StringComparer.OrdinalIgnoreCase);
    if (ids.Count == 0)
      return result;

    var users = await db.GetCollection<BsonDocument>("users")
      .Find(Builders<BsonDocument>.Filter.In("_id", ids))
      .Project(Builders<BsonDocument>.Projection.Include("_id").Include("projects"))
      .ToListAsync();

    foreach (var user in users)
    {
      var active = (user.TryGetValue("projects", out var list) && list is BsonArray memberships ? memberships : [])
        .OfType<BsonDocument>()
        .Where(m => !m.TryGetValue("isActive", out var flag) || flag.ToBoolean())
        .Select(m => m.GetValue("projectId", BsonNull.Value))
        .Where(p => !p.IsBsonNull)
        .Distinct()
        .ToList();

      if (active.Count == 1)
        result[IdText(user["_id"])] = active[0];
    }

    return result;
  }

  /// <summary>Id em texto, gravado como Guid binario ou como texto.</summary>
  private static string IdText(BsonValue id)
    => id is BsonBinaryData binary && binary.SubType is BsonBinarySubType.UuidLegacy or BsonBinarySubType.UuidStandard
      ? binary.ToGuid(binary.SubType == BsonBinarySubType.UuidLegacy ? GuidRepresentation.CSharpLegacy : GuidRepresentation.Standard).ToString()
      : id.ToString()!;

  private static string? Text(BsonDocument document, string field)
    => document.TryGetValue(field, out var value) && value.IsString && !string.IsNullOrWhiteSpace(value.AsString)
      ? value.AsString.Trim()
      : null;
}
