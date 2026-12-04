using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Squads: projeto de cada squad legada (<c>squads.projectId</c> nulo ou ausente).
///
/// A tela de Equipes passou a associar a squad a um projeto na criacao e na edicao. As squads
/// antigas ficaram sem projeto, o que as torna globais: aparecem na listagem de todos os projetos.
/// Esta migration atribui o projeto so quando da para provar: todas as referencias a squad, nos
/// vinculos das pessoas (<c>users.projects[].squadIds[]</c>, ativos ou nao) e nas atividades
/// (<c>activities.squadId</c>), apontam para UM mesmo projeto, e esse projeto existe. Squad sem
/// referencia, ou citada em mais de um projeto, fica global e o administrador decide na tela.
/// O projeto e gravado como o <c>ProjectIdSerializer</c> grava (Guid binario CSharpLegacy).
///
/// Idempotente: so toca squad ainda sem projeto.
/// </summary>
public class M033_SquadProjectBackfill : IMigration
{
  public string Version => "1.32.0";
  public string Name => "Squads: projeto das squads legadas atribuido pelos vinculos e atividades que as citam";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var db = context.Database;
    var squads = db.GetCollection<BsonDocument>("squads");

    var withoutProject = Builders<BsonDocument>.Filter.Or(
      Builders<BsonDocument>.Filter.Exists("projectId", false),
      Builders<BsonDocument>.Filter.Eq("projectId", BsonNull.Value));
    var pending = await squads.Find(withoutProject)
      .Project(Builders<BsonDocument>.Projection.Include("_id"))
      .ToListAsync();
    if (pending.Count == 0)
    {
      Console.WriteLine("  [SKIP] nenhuma squad sem projeto.");
      return;
    }

    var pendingIds = pending.Select(s => IdText(s["_id"])).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var references = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
    void Cite(BsonValue squadId, BsonValue project)
    {
      if (squadId.IsBsonNull || project.IsBsonNull) return;
      var key = IdText(squadId);
      if (!pendingIds.Contains(key)) return;
      if (!references.TryGetValue(key, out var projects))
        references[key] = projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      projects.Add(IdText(project));
    }

    await CollectFromMembershipsAsync(db, Cite);
    await CollectFromActivitiesAsync(db, Cite);

    var existingProjects = (await db.GetCollection<BsonDocument>("projects")
        .Find(Builders<BsonDocument>.Filter.Empty)
        .Project(Builders<BsonDocument>.Projection.Include("_id"))
        .ToListAsync())
      .Select(p => IdText(p["_id"]))
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    int assigned = 0, unreferenced = 0, ambiguous = 0, missingProject = 0;
    foreach (var squad in pending)
    {
      if (!references.TryGetValue(IdText(squad["_id"]), out var projects) || projects.Count == 0)
      {
        unreferenced++;
        continue;
      }
      if (projects.Count > 1)
      {
        ambiguous++;
        continue;
      }

      var project = projects.First();
      if (!existingProjects.Contains(project) || !Guid.TryParse(project, out var projectGuid))
      {
        missingProject++;
        continue;
      }

      await squads.UpdateOneAsync(
        Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", squad["_id"]), withoutProject),
        Builders<BsonDocument>.Update
          .Set("projectId", new BsonBinaryData(projectGuid, GuidRepresentation.CSharpLegacy))
          .Set("updatedAt", DateTime.UtcNow));
      assigned++;
    }

    Console.WriteLine(
      $"  [OK] {assigned} de {pending.Count} squad(s) sem projeto atribuida(s); ficaram globais: "
      + $"{unreferenced} sem referencia, {ambiguous} citada(s) em mais de um projeto, "
      + $"{missingProject} citada(s) em projeto inexistente.");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [OK] nada a desfazer; o projectId atribuido as squads e mantido (e dado, nao estrutura).");
    return Task.CompletedTask;
  }

  /// <summary>Vinculos das pessoas: cada <c>users.projects[]</c> cita suas squads em
  /// <c>squadIds[]</c>, como objeto <c>{ squadId }</c> ou, no formato antigo, o id direto.</summary>
  private static async Task CollectFromMembershipsAsync(IMongoDatabase db, Action<BsonValue, BsonValue> cite)
  {
    var users = await db.GetCollection<BsonDocument>("users")
      .Find(Builders<BsonDocument>.Filter.Empty)
      .Project(Builders<BsonDocument>.Projection.Include("projects"))
      .ToListAsync();

    foreach (var user in users)
    {
      var memberships = user.TryGetValue("projects", out var list) && list is BsonArray array ? array : [];
      foreach (var membership in memberships.OfType<BsonDocument>())
      {
        var project = membership.GetValue("projectId", BsonNull.Value);
        var refs = membership.TryGetValue("squadIds", out var squadList) && squadList is BsonArray squadArray ? squadArray : [];
        foreach (var squadRef in refs)
          cite(squadRef is BsonDocument doc ? doc.GetValue("squadId", BsonNull.Value) : squadRef, project);
      }
    }
  }

  /// <summary>Atividades: <c>activities.squadId</c> e a squad dona, <c>projectId</c> o projeto.</summary>
  private static async Task CollectFromActivitiesAsync(IMongoDatabase db, Action<BsonValue, BsonValue> cite)
  {
    var activities = await db.GetCollection<BsonDocument>("activities")
      .Find(Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Exists("squadId"),
        Builders<BsonDocument>.Filter.Ne("squadId", BsonNull.Value)))
      .Project(Builders<BsonDocument>.Projection.Include("squadId").Include("projectId"))
      .ToListAsync();

    foreach (var activity in activities)
      cite(activity["squadId"], activity.GetValue("projectId", BsonNull.Value));
  }

  /// <summary>Id em texto, gravado como Guid binario ou como texto.</summary>
  private static string IdText(BsonValue id)
    => id is BsonBinaryData binary && binary.SubType is BsonBinarySubType.UuidLegacy or BsonBinarySubType.UuidStandard
      ? binary.ToGuid(binary.SubType == BsonBinarySubType.UuidLegacy ? GuidRepresentation.CSharpLegacy : GuidRepresentation.Standard).ToString()
      : id.ToString()!.Trim();
}
