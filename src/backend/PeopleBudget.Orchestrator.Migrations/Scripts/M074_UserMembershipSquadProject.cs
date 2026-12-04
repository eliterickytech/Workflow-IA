using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Corrige vinculos de usuario gravados no projeto errado. O cadastro de usuario do Portal gravava o
/// vinculo (<c>users.projects[]</c>) no projeto ativo da sessao de quem cadastrava, e nao no projeto da
/// equipe escolhida: a lista mostrava a equipe de um projeto e o cadastro, outro.
///
/// <list type="bullet">
/// <item>Vinculo cujas equipes de projeto sao todas de OUTRO projeto: passa para o projeto delas.</item>
/// <item>Se a pessoa ja tem vinculo nesse projeto: equipes e funcoes sao mescladas nele e o vinculo
/// errado e removido.</item>
/// <item>Equipes de projetos diferentes no mesmo vinculo: nao mexe, so avisa (<c>[WARN]</c>).</item>
/// <item>Equipe global (<c>projectId</c> nulo) ou inexistente nao decide o projeto.</item>
/// </list>
///
/// Idempotente: um vinculo ja no projeto das equipes nao e tocado.
/// </summary>
public sealed class M074_UserMembershipSquadProject : IMigration
{
  /// <inheritdoc />
  public string Version => "1.73.0";

  /// <inheritdoc />
  public string Name => "Usuarios: vinculo no projeto das equipes, e nao no projeto da sessao de quem cadastrou";

  /// <inheritdoc />
  public async Task UpAsync(IMongoMigrationContext context)
  {
    var squadProjects = await LoadSquadProjectsAsync(context.Database);
    var users = context.Database.GetCollection<BsonDocument>("users");
    var all = await users.Find(Builders<BsonDocument>.Filter.Exists("projects")).ToListAsync();
    var skipped = 0;

    foreach (var user in all)
    {
      if (!user.TryGetValue("projects", out var raw) || raw is not BsonArray memberships) continue;
      var changed = false;

      foreach (var membership in memberships.OfType<BsonDocument>().ToList())
      {
        var email = membership.GetValue("email", "?").ToString();
        var targets = SquadIdsOf(membership)
          .Where(squadProjects.ContainsKey)
          .Select(id => squadProjects[id])
          .Where(p => p != BsonNull.Value)
          .Distinct()
          .ToList();

        if (targets.Count == 0) { skipped++; continue; }
        if (targets.Count > 1)
        {
          Console.WriteLine($"  [WARN] {email}: equipes de projetos diferentes no mesmo vinculo; nada alterado.");
          continue;
        }

        var target = targets[0];
        if (membership.GetValue("projectId", BsonNull.Value) == target) { skipped++; continue; }

        var existing = memberships.OfType<BsonDocument>()
          .FirstOrDefault(m => !ReferenceEquals(m, membership) && m.GetValue("projectId", BsonNull.Value) == target);
        if (existing is null)
        {
          membership["projectId"] = target;
          Console.WriteLine($"  [OK] {email}: vinculo movido para o projeto da equipe.");
        }
        else
        {
          MergeRefs(membership, existing, "squadIds", "squadId");
          MergeRefs(membership, existing, "roleIds", "roleId");
          memberships.Remove(membership);
          Console.WriteLine($"  [OK] {email}: vinculo mesclado no ja existente do projeto da equipe.");
        }
        changed = true;
      }

      if (changed)
        await users.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", user["_id"]), user);
    }

    Console.WriteLine($"  [SKIP] {skipped} vinculo(s) ja no projeto das equipes ou sem equipe de projeto.");
  }

  /// <summary>Sem volta: o projeto anterior era o da sessao de quem cadastrou, nao um dado do usuario.</summary>
  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] M074 nao tem volta: o projeto anterior do vinculo era erro de cadastro.");
    return Task.CompletedTask;
  }

  /// <summary>Equipe (<c>_id</c>) para o projeto dela (<c>BsonNull</c> = equipe global).</summary>
  private static async Task<Dictionary<BsonValue, BsonValue>> LoadSquadProjectsAsync(IMongoDatabase database)
  {
    var squads = await database.GetCollection<BsonDocument>("squads")
      .Find(FilterDefinition<BsonDocument>.Empty)
      .Project(Builders<BsonDocument>.Projection.Include("projectId"))
      .ToListAsync();
    return squads.ToDictionary(s => s["_id"], s => s.GetValue("projectId", BsonNull.Value));
  }

  private static IEnumerable<BsonValue> SquadIdsOf(BsonDocument membership)
    => membership.GetValue("squadIds", new BsonArray()) is BsonArray refs
      ? refs.OfType<BsonDocument>().Where(r => r.Contains("squadId")).Select(r => r["squadId"])
      : [];

  /// <summary>Acrescenta ao vinculo de destino as referencias (<c>{_id, campo}</c>) que ele ainda nao tem.</summary>
  private static void MergeRefs(BsonDocument from, BsonDocument into, string array, string field)
  {
    if (!into.TryGetValue(array, out var raw) || raw is not BsonArray target)
    {
      target = new BsonArray();
      into[array] = target;
    }
    var present = target.OfType<BsonDocument>().Where(r => r.Contains(field)).Select(r => r[field]).ToHashSet();
    if (!from.TryGetValue(array, out var source) || source is not BsonArray refs) return;
    foreach (var value in refs.OfType<BsonDocument>().Where(r => r.Contains(field)).Select(r => r[field]))
    {
      if (!present.Add(value)) continue;
      target.Add(new BsonDocument
      {
        { "_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.CSharpLegacy) },
        { field, value },
      });
    }
  }
}
