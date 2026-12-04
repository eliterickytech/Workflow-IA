using System.Text;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Agents;
namespace PeopleBudget.Orchestrator.Infrastructure.Agents;

/// <summary>
/// Resolver multi-estagio com cache in-memory simples. Carrega todos os
/// agentes uma vez e indexa por nome canonico + variantes normalizadas.
/// </summary>
public class MongoAgentResolver : IAgentResolver
{
  private readonly IMongoCollection<BsonDocument> _agents;
  private Dictionary<string, (Guid Id, string Name)>? _cache;
  private readonly SemaphoreSlim _lock = new(1, 1);

  private static readonly string[] TierSuffixes =
    { "_sdd_simple", "_basic", "_middle", "_hard" };

  public MongoAgentResolver(IMongoDatabase db)
  {
    _agents = db.GetCollection<BsonDocument>("agents");
  }

  public async Task<(Guid? AgentId, string AgentName)> ResolveAsync(string input, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(input)) return (null, string.Empty);

    var raw = input.Trim();

    if (Guid.TryParse(raw, out var asGuid))
    {
      var cache = await EnsureCacheAsync(ct);
      if (cache.TryGetValue(asGuid.ToString(), out var hit))
        return (hit.Id, hit.Name);
      return (asGuid, raw);
    }

    var c = await EnsureCacheAsync(ct);

    if (c.TryGetValue(raw.ToLowerInvariant(), out var direct))
      return (direct.Id, direct.Name);

    var stripped = StripTierSuffix(raw);
    var pascal = SnakeToPascal(stripped);
    if (c.TryGetValue(pascal.ToLowerInvariant(), out var resolved))
      return (resolved.Id, resolved.Name);

    return (null, raw);
  }

  private async Task<Dictionary<string, (Guid Id, string Name)>> EnsureCacheAsync(CancellationToken ct)
  {
    if (_cache != null) return _cache;
    await _lock.WaitAsync(ct);
    try
    {
      if (_cache != null) return _cache;
      var docs = await _agents.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(ct);
      var map = new Dictionary<string, (Guid, string)>(StringComparer.OrdinalIgnoreCase);
      foreach (var d in docs)
      {
        var name = d.GetValue("name", BsonString.Empty).AsString;
        if (string.IsNullOrEmpty(name)) continue;

        Guid id;
        var rawId = d["_id"];
        if (rawId.IsString && Guid.TryParse(rawId.AsString, out var g)) id = g;
        else if (rawId.IsBsonBinaryData && rawId.AsBsonBinaryData.SubType == BsonBinarySubType.UuidLegacy)
          id = new Guid(rawId.AsBsonBinaryData.Bytes);
        else continue;

        map[name] = (id, name);
        map[name.ToLowerInvariant()] = (id, name);
        map[id.ToString()] = (id, name);
      }
      _cache = map;
      return map;
    }
    finally { _lock.Release(); }
  }

  private static string StripTierSuffix(string s)
  {
    foreach (var suf in TierSuffixes)
      if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
        return s[..^suf.Length];
    return s;
  }

  /// <summary>"expert_developer" -> "ExpertDeveloper". Aceita kebab ou snake.</summary>
  private static string SnakeToPascal(string s)
  {
    var sb = new StringBuilder(s.Length);
    var upper = true;
    foreach (var ch in s)
    {
      if (ch == '_' || ch == '-' || ch == ' ') { upper = true; continue; }
      sb.Append(upper ? char.ToUpperInvariant(ch) : ch);
      upper = false;
    }
    return sb.ToString();
  }
}
