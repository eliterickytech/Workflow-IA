using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Scripts, versoes e execucoes em BSON explicito. Ids e referencias em CSUUID (BinData 3,
/// CSharpLegacy), como o resto do banco. Pipeline, filtro e update ficam como o TEXTO que o
/// usuario editou: guardados como documento, os operadores com <c>$</c> no nome de campo
/// (<c>$param</c>, <c>$match</c>) esbarrariam nas restricoes de nome do servidor.
/// </summary>
public sealed class MongoDbScriptStore(IMongoDatabase database) : IDbScriptStore
{
  public const string ScriptsCollection = "db_scripts";
  public const string VersionsCollection = "db_script_versions";
  public const string RunsCollection = "db_script_runs";

  private readonly IMongoCollection<BsonDocument> _scripts = database.GetCollection<BsonDocument>(ScriptsCollection);
  private readonly IMongoCollection<BsonDocument> _versions = database.GetCollection<BsonDocument>(VersionsCollection);
  private readonly IMongoCollection<BsonDocument> _runs = database.GetCollection<BsonDocument>(RunsCollection);

  public async Task<IReadOnlyList<DbScript>> ListAsync(Guid projectId, bool includeInactive, CancellationToken ct)
  {
    var f = Builders<BsonDocument>.Filter;
    var filter = f.Eq("projectId", Id(projectId));
    if (!includeInactive) filter &= f.Eq("isActive", true);
    var docs = await _scripts.Find(filter).Sort(new BsonDocument { { "category", 1 }, { "name", 1 } }).ToListAsync(ct);
    return docs.Select(ToScript).ToList();
  }

  public async Task<DbScript?> GetAsync(Guid id, CancellationToken ct)
  {
    var doc = await _scripts.Find(new BsonDocument("_id", Id(id))).FirstOrDefaultAsync(ct);
    return doc is null ? null : ToScript(doc);
  }

  public async Task<DbScript?> GetByKeyAsync(Guid projectId, string key, CancellationToken ct)
  {
    var doc = await _scripts.Find(new BsonDocument { { "projectId", Id(projectId) }, { "key", key } }).FirstOrDefaultAsync(ct);
    return doc is null ? null : ToScript(doc);
  }

  public Task InsertAsync(DbScript script, CancellationToken ct)
    => _scripts.InsertOneAsync(ToDocument(script), cancellationToken: ct);

  public Task ReplaceAsync(DbScript script, CancellationToken ct)
    => _scripts.ReplaceOneAsync(new BsonDocument("_id", Id(script.Id)), ToDocument(script), cancellationToken: ct);

  public Task InsertVersionAsync(DbScriptVersion version, CancellationToken ct)
    => _versions.InsertOneAsync(new BsonDocument
    {
      { "_id", Id(version.Id) }, { "scriptId", Id(version.ScriptId) }, { "version", version.Version },
      { "snapshot", ToDocument(version.Snapshot) }, { "changedBy", Id(version.ChangedBy) }, { "changedAt", version.ChangedAt },
    }, cancellationToken: ct);

  public async Task<IReadOnlyList<DbScriptVersion>> ListVersionsAsync(Guid scriptId, CancellationToken ct)
  {
    var docs = await _versions.Find(new BsonDocument("scriptId", Id(scriptId))).Sort(new BsonDocument("version", -1)).ToListAsync(ct);
    return docs.Select(d => new DbScriptVersion(
      Guid(d["_id"]), Guid(d["scriptId"]), d["version"].ToInt32(), ToScript(d["snapshot"].AsBsonDocument),
      Guid(d["changedBy"]), d["changedAt"].ToUniversalTime())).ToList();
  }

  public Task InsertRunAsync(DbScriptRun run, CancellationToken ct)
    => _runs.InsertOneAsync(ToDocument(run), cancellationToken: ct);

  public Task ReplaceRunAsync(DbScriptRun run, CancellationToken ct)
    => _runs.ReplaceOneAsync(new BsonDocument("_id", Id(run.Id)), ToDocument(run), cancellationToken: ct);

  public async Task<DbScriptRun?> GetRunAsync(Guid id, CancellationToken ct)
  {
    var doc = await _runs.Find(new BsonDocument("_id", Id(id))).FirstOrDefaultAsync(ct);
    return doc is null ? null : ToRun(doc);
  }

  public async Task<IReadOnlyList<DbScriptRun>> ListRunsAsync(Guid projectId, Guid? scriptId, int limit, CancellationToken ct)
  {
    var f = Builders<BsonDocument>.Filter;
    var filter = f.Eq("projectId", Id(projectId));
    if (scriptId is Guid sid) filter &= f.Eq("scriptId", Id(sid));
    var docs = await _runs.Find(filter).Sort(new BsonDocument("createdAt", -1)).Limit(Math.Clamp(limit, 1, 200)).ToListAsync(ct);
    return docs.Select(ToRun).ToList();
  }

  public async Task<IReadOnlyList<DbScriptRun>> ListUnfinishedRunsAsync(string host, CancellationToken ct)
  {
    var f = Builders<BsonDocument>.Filter;
    var docs = await _runs.Find(f.Eq("host", host)
      & f.In("status", new[] { DbScriptRunStatuses.Queued, DbScriptRunStatuses.Running })).ToListAsync(ct);
    return docs.Select(ToRun).ToList();
  }

  internal static BsonDocument ToDocument(DbScript s) => new()
  {
    { "_id", Id(s.Id) },
    { "projectId", s.ProjectId is Guid p ? Id(p) : BsonNull.Value },
    { "key", s.Key },
    { "name", s.Name },
    { "description", s.Description },
    { "category", s.Category },
    { "version", s.Version },
    { "isActive", s.IsActive },
    { "capabilities", new BsonArray(s.Capabilities) },
    { "environments", new BsonArray(s.Environments) },
    { "parameters", new BsonArray(s.Parameters.Select(p => new BsonDocument
      {
        { "name", p.Name }, { "type", p.Type }, { "required", p.Required },
        { "label", Text(p.Label) }, { "description", Text(p.Description) },
      })) },
    { "steps", new BsonArray(s.Steps.Select(st => new BsonDocument
      {
        { "id", st.Id }, { "kind", st.Kind }, { "collection", st.Collection },
        { "pipeline", Text(st.Pipeline) }, { "filter", Text(st.Filter) }, { "update", Text(st.Update) },
        { "columns", st.Columns is null ? BsonNull.Value : new BsonArray(st.Columns) },
      })) },
    { "legacySource", Text(s.LegacySource) },
    { "createdBy", Id(s.CreatedBy) },
    { "createdAt", s.CreatedAt },
    { "updatedBy", s.UpdatedBy is Guid u ? Id(u) : BsonNull.Value },
    { "updatedAt", s.UpdatedAt },
  };

  internal static DbScript ToScript(BsonDocument d) => new(
    Guid(d["_id"]),
    OptionalGuid(d, "projectId"),
    d["key"].AsString,
    d.GetValue("name", d["key"]).AsString,
    OptionalText(d, "description") ?? string.Empty,
    OptionalText(d, "category") ?? string.Empty,
    d.GetValue("version", 1).ToInt32(),
    d.GetValue("isActive", false).ToBoolean(),
    Strings(d, "capabilities"),
    Strings(d, "environments"),
    d.GetValue("parameters", new BsonArray()).AsBsonArray.OfType<BsonDocument>().Select(p => new DbScriptParameter(
      p["name"].AsString, p.GetValue("type", DbScriptParameterTypes.String).AsString, p.GetValue("required", false).ToBoolean(),
      OptionalText(p, "label"), OptionalText(p, "description"))).ToList(),
    d.GetValue("steps", new BsonArray()).AsBsonArray.OfType<BsonDocument>().Select(st => new DbScriptStep(
      st["id"].AsString, st["kind"].AsString, st.GetValue("collection", string.Empty).AsString,
      OptionalText(st, "pipeline"), OptionalText(st, "filter"), OptionalText(st, "update"),
      st.GetValue("columns", BsonNull.Value) is BsonArray cols ? cols.Select(c => c.AsString).ToList() : null)).ToList(),
    OptionalText(d, "legacySource"),
    OptionalGuid(d, "createdBy") ?? System.Guid.Empty,
    d.GetValue("createdAt", BsonNull.Value) is { IsBsonDateTime: true } c ? c.ToUniversalTime() : DateTime.MinValue,
    OptionalGuid(d, "updatedBy"),
    d.GetValue("updatedAt", BsonNull.Value) is { IsBsonDateTime: true } u ? u.ToUniversalTime() : DateTime.MinValue);

  internal static BsonDocument ToDocument(DbScriptRun r) => new()
  {
    { "_id", Id(r.Id) },
    { "projectId", Id(r.ProjectId) },
    { "scriptId", Id(r.ScriptId) },
    { "scriptKey", r.ScriptKey },
    { "scriptVersion", r.ScriptVersion },
    { "environment", r.Environment },
    { "tenant", r.Tenant },
    { "tenantDatabase", r.TenantDatabase },
    { "parameters", new BsonDocument(r.Parameters.Select(p => new BsonElement(p.Key, p.Value))) },
    { "mode", r.Mode },
    { "dryRunId", r.DryRunId is Guid dr ? Id(dr) : BsonNull.Value },
    { "issue", Text(r.Issue) },
    { "outputDirectory", r.OutputDirectory },
    { "status", r.Status },
    { "progress", new BsonDocument
      {
        { "percent", r.Progress.Percent }, { "processed", r.Progress.Processed },
        { "total", r.Progress.Total }, { "stepId", Text(r.Progress.StepId) },
      } },
    { "files", new BsonArray(r.Files.Select(f => new BsonDocument
      { { "stepId", f.StepId }, { "path", f.Path }, { "rows", f.Rows }, { "role", f.Role } })) },
    { "writeResults", new BsonArray(r.WriteResults.Select(w => new BsonDocument
      {
        { "stepId", w.StepId }, { "kind", w.Kind }, { "matched", w.Matched }, { "modified", w.Modified },
        { "deleted", w.Deleted }, { "simulated", w.Simulated },
      })) },
    { "requestedBy", Id(r.RequestedBy) },
    { "origin", r.Origin },
    { "host", r.Host },
    { "createdAt", r.CreatedAt },
    { "startedAt", r.StartedAt is DateTime s ? s : BsonNull.Value },
    { "finishedAt", r.FinishedAt is DateTime f ? f : BsonNull.Value },
    { "error", Text(r.Error) },
    { "readWindow", r.ReadWindow is { } window ? new BsonDocument { { "from", window.From }, { "to", window.To } } : BsonNull.Value },
  };

  internal static DbScriptRun ToRun(BsonDocument d)
  {
    var progress = d.GetValue("progress", new BsonDocument()).AsBsonDocument;
    return new DbScriptRun(
      Guid(d["_id"]),
      Guid(d["projectId"]),
      Guid(d["scriptId"]),
      d["scriptKey"].AsString,
      d["scriptVersion"].ToInt32(),
      d["environment"].AsString,
      d["tenant"].AsString,
      d["tenantDatabase"].AsString,
      d.GetValue("parameters", new BsonDocument()).AsBsonDocument.ToDictionary(e => e.Name, e => e.Value.AsString),
      d["mode"].AsString,
      OptionalGuid(d, "dryRunId"),
      OptionalText(d, "issue"),
      d.GetValue("outputDirectory", string.Empty).AsString,
      d["status"].AsString,
      new DbScriptRunProgress(progress.GetValue("percent", 0).ToInt32(), progress.GetValue("processed", 0L).ToInt64(),
        progress.GetValue("total", 0L).ToInt64(), OptionalText(progress, "stepId")),
      d.GetValue("files", new BsonArray()).AsBsonArray.OfType<BsonDocument>().Select(f => new DbScriptRunFile(
        f["stepId"].AsString, f["path"].AsString, f["rows"].ToInt64(), f["role"].AsString)).ToList(),
      d.GetValue("writeResults", new BsonArray()).AsBsonArray.OfType<BsonDocument>().Select(w => new DbScriptWriteResult(
        w["stepId"].AsString, w["kind"].AsString, w["matched"].ToInt64(), w["modified"].ToInt64(),
        w["deleted"].ToInt64(), w["simulated"].ToBoolean())).ToList(),
      Guid(d["requestedBy"]),
      d.GetValue("origin", string.Empty).AsString,
      d.GetValue("host", string.Empty).AsString,
      d["createdAt"].ToUniversalTime(),
      d.GetValue("startedAt", BsonNull.Value) is { IsBsonDateTime: true } s ? s.ToUniversalTime() : null,
      d.GetValue("finishedAt", BsonNull.Value) is { IsBsonDateTime: true } f2 ? f2.ToUniversalTime() : null,
      OptionalText(d, "error"),
      d.GetValue("readWindow", BsonNull.Value) is BsonDocument window
        ? new DbScriptReadWindow(window["from"].ToUniversalTime(), window["to"].ToUniversalTime()) : null);
  }

  private static BsonBinaryData Id(Guid id) => new(id, GuidRepresentation.CSharpLegacy);

  private static Guid Guid(BsonValue value) => value is BsonBinaryData binary
    ? binary.SubType == BsonBinarySubType.UuidStandard
      ? binary.ToGuid(GuidRepresentation.Standard)
      : binary.ToGuid(GuidRepresentation.CSharpLegacy)
    : System.Guid.Parse(value.ToString()!);

  private static Guid? OptionalGuid(BsonDocument d, string name)
    => d.GetValue(name, BsonNull.Value) is { IsBsonNull: false } v ? Guid(v) : null;

  private static BsonValue Text(string? value) => value is null ? BsonNull.Value : value;

  private static string? OptionalText(BsonDocument d, string name)
    => d.GetValue(name, BsonNull.Value) is { IsString: true } v ? v.AsString : null;

  private static IReadOnlyList<string> Strings(BsonDocument d, string name)
    => d.GetValue(name, new BsonArray()).AsBsonArray.Select(v => v.AsString).ToList();
}
