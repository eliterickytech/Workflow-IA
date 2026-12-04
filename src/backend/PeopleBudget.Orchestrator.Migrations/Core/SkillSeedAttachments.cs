using System.Reflection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Migrations.Core;

/// <summary>
/// Anexos de skill da carga inicial: os arquivos de <c>Seed/skill-attachments/&lt;skill&gt;/</c>,
/// embutidos como <c>skill-attachment:&lt;skill&gt;\&lt;caminho&gt;</c>, viram anexos da skill de
/// mesmo nome no banco.
///
/// <para>Fica fora de uma migration so porque precisa rodar mais de uma vez. A M006 fez a carga,
/// mas rodou neste banco quando so parte dos arquivos estava na pasta; como a versao ficou
/// marcada como aplicada, o resto nunca entrou, e o <c>template.md</c> do extrator do TDN nao
/// chegava ao disco. Rodar de novo e seguro: anexo ja presente com o mesmo caminho nao e
/// sobrescrito, porque o banco e a verdade e a carga so preenche o que falta.</para>
/// </summary>
public static class SkillSeedAttachments
{
  /// <summary>Prefixo do nome logico dos recursos embutidos (csproj). O separador que vem depois
  /// dele e tolerado em qualquer forma: o MSBuild ja descartou um <c>|</c> silenciosamente.</summary>
  private const string ResourcePrefix = "skill-attachment";

  /// <summary>Grava os anexos da carga que faltam em cada skill e devolve quantos gravou.</summary>
  /// <param name="skills">Colecao <c>skills</c>.</param>
  public static async Task<int> AttachMissingAsync(IMongoCollection<BsonDocument> skills)
  {
    var assembly = Assembly.GetExecutingAssembly();
    var bySkill = assembly.GetManifestResourceNames()
      .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
      .Select(name => (Resource: name, Relative: name[ResourcePrefix.Length..].TrimStart(':', '|', '/').Replace('\\', '/')))
      .Where(entry => entry.Relative.Contains('/'))
      .Select(entry => (entry.Resource, Skill: entry.Relative.Split('/')[0], Path: entry.Relative[(entry.Relative.IndexOf('/') + 1)..]))
      .GroupBy(entry => entry.Skill, StringComparer.OrdinalIgnoreCase);

    var attached = 0;
    foreach (var group in bySkill)
    {
      var filter = Builders<BsonDocument>.Filter.Eq("name", group.Key);
      var copies = await skills.Find(filter).ToListAsync();
      if (copies.Count == 0)
      {
        Console.WriteLine($"  [SKIP] skill '{group.Key}' nao existe; anexos da carga inicial ignorados.");
        continue;
      }

      foreach (var skill in copies)
      {
        var current = skill.TryGetValue("attachments", out var value) && value is BsonArray array
          ? array.OfType<BsonDocument>().ToList()
          : new List<BsonDocument>();
        var known = current.Select(a => a.GetValue("path", string.Empty).AsString).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = new List<string>();
        foreach (var entry in group)
        {
          if (known.Contains(entry.Path))
            continue;

          using var stream = assembly.GetManifestResourceStream(entry.Resource)!;
          using var reader = new StreamReader(stream);
          current.Add(new BsonDocument { { "path", entry.Path }, { "content", await reader.ReadToEndAsync() } });
          added.Add(entry.Path);
        }

        if (added.Count == 0)
          continue;

        await skills.UpdateOneAsync(
          Builders<BsonDocument>.Filter.Eq("_id", skill["_id"]),
          Builders<BsonDocument>.Update.Set("attachments", new BsonArray(current)));
        attached += added.Count;
        Console.WriteLine($"  [OK] '{group.Key}': {string.Join(", ", added)}");
      }
    }

    Console.WriteLine($"  [OK] {attached} anexo(s) de skill gravado(s) a partir da carga inicial.");
    return attached;
  }
}
