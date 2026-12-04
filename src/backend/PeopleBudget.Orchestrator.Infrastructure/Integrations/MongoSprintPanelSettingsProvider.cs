using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Infrastructure.Integrations;

/// <summary>
/// Le <c>project_settings.sprintPanel</c> como documento solto, sem passar pelo
/// aggregate tipado. Motivo: nomes de status mudam por board e sao configuracao,
/// nao schema — nao merecem migration a cada ajuste. A secao nasce quando o usuario
/// salva pela tela; ate la vale <see cref="SprintPanelSettings.Default"/>.
/// </summary>
public sealed class MongoSprintPanelSettingsProvider : ISprintPanelSettingsProvider
{
  private const string DefaultProjectKey = "DRHOPERACAO";

  private readonly IMongoCollection<BsonDocument> _collection;
  private readonly ILogger<MongoSprintPanelSettingsProvider> _logger;

  public MongoSprintPanelSettingsProvider(
    IMongoDatabase database, ILogger<MongoSprintPanelSettingsProvider> logger)
  {
    _collection = database.GetCollection<BsonDocument>("project_settings");
    _logger = logger;
  }

  public async Task<SprintPanelSettings> GetAsync(Guid projectId, CancellationToken ct = default)
  {
    try
    {
      var filter = Builders<BsonDocument>.Filter.Eq("projectId", new BsonBinaryData(
        projectId, GuidRepresentation.CSharpLegacy));
      var document = await _collection.Find(filter).FirstOrDefaultAsync(ct);

      if (document is null || !document.TryGetValue("sprintPanel", out var raw)
          || raw is not BsonDocument section)
      {
        return SprintPanelSettings.Default(DefaultProjectKey);
      }

      return Parse(section);
    }
    catch (OperationCanceledException) { throw; }
    catch (Exception ex)
    {
      _logger.LogWarning(
        ex, "SprintPanelSettings: falha ao ler configuracao do projeto {ProjectId}.", projectId);
      return SprintPanelSettings.Default(DefaultProjectKey);
    }
  }

  /// <summary>Cada campo ausente cai no default, para configuracao parcial nao
  /// derrubar o painel inteiro.</summary>
  private static SprintPanelSettings Parse(BsonDocument section)
  {
    var fallback = SprintPanelSettings.Default(DefaultProjectKey);

    var projectKey = section.TryGetValue("projectKey", out var key) && key.IsString
      ? key.AsString
      : fallback.ProjectKey;

    var statusMap = section.TryGetValue("statusMap", out var map) && map is BsonDocument mapDoc
      ? ParseStatusMap(mapDoc, fallback.StatusMap)
      : fallback.StatusMap;

    var reworkTypes = ReadArray(section, "reworkIssueTypes", fallback.ReworkIssueTypes);
    var linkTypes = ReadArray(section, "reworkOriginLinkTypes", fallback.ReworkOriginLinkTypes);

    var stalled = section.TryGetValue("stalledAfterBusinessDays", out var days) && days.IsInt32
      ? days.AsInt32
      : fallback.StalledAfterBusinessDays;

    return new SprintPanelSettings(projectKey, statusMap, reworkTypes, linkTypes, stalled, ParseTeams(section));
  }

  /// <summary><c>teams: [{ key, name, boardIds: [..] }]</c>; item incompleto e ignorado e lista vazia cai nos padroes.</summary>
  private static IReadOnlyList<SprintPanelTeam>? ParseTeams(BsonDocument section)
  {
    if (!section.TryGetValue("teams", out var raw) || raw is not BsonArray array) return null;
    var teams = array.OfType<BsonDocument>()
      .Select(t => new SprintPanelTeam(
        t.GetValue("key", BsonNull.Value) is { IsString: true } k ? k.AsString : string.Empty,
        t.GetValue("name", BsonNull.Value) is { IsString: true } n ? n.AsString : string.Empty,
        t.GetValue("boardIds", BsonNull.Value) is BsonArray ids
          ? [.. ids.Where(i => i.IsNumeric).Select(i => i.ToInt64())]
          : []))
      .Where(t => t.Key.Length > 0 && t.Name.Length > 0 && t.BoardIds.Count > 0)
      .ToList();
    return teams.Count > 0 ? teams : null;
  }

  private static IReadOnlyDictionary<string, IReadOnlyList<string>> ParseStatusMap(
    BsonDocument document, IReadOnlyDictionary<string, IReadOnlyList<string>> fallback)
  {
    var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    foreach (var bucket in new[]
    {
      SprintPanelBuckets.Todo, SprintPanelBuckets.Development, SprintPanelBuckets.CodeReview,
      SprintPanelBuckets.Testing, SprintPanelBuckets.Done, SprintPanelBuckets.Excluded,
    })
    {
      var configured = ReadArray(document, bucket, []);
      result[bucket] = configured.Count > 0
        ? configured
        : fallback.TryGetValue(bucket, out var d) ? d : [];
    }

    return result;
  }

  private static IReadOnlyList<string> ReadArray(
    BsonDocument document, string field, IReadOnlyList<string> fallback)
  {
    if (!document.TryGetValue(field, out var value) || value is not BsonArray array) return fallback;

    var items = array.Where(v => v.IsString).Select(v => v.AsString).ToList();
    return items.Count > 0 ? items : fallback;
  }
}
