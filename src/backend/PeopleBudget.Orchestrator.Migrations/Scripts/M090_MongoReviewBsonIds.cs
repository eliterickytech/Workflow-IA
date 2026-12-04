using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

public sealed class M090_MongoReviewBsonIds : IMigration
{
  public string Version => "1.89.0";
  public string Name => "Revisoes MongoDB em BSON nativo com identificadores CSUUID";

  private static readonly string[] Collections = ["mongo_reviews", "mongo_read_captures", "mongo_review_runs"];
  private static readonly HashSet<string> IdFields = ["_id", "projectId", "activityId", "executionId", "ownerUserId", "reviewId", "specialistRunId", "beforeCaptureId", "afterCaptureId"];
  private static readonly HashSet<string> DateFields = ["createdAt", "capturedAt", "startedAt"];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var plans = new List<(IMongoCollection<BsonDocument> Collection, BsonDocument Original, BsonDocument Updated)>();
    var snapshots = new Dictionary<string, List<BsonDocument>>();
    foreach (var name in Collections)
    {
      var collection = context.Database.GetCollection<BsonDocument>(name);
      var documents = await collection.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
      snapshots[name] = documents;
      var targets = new Dictionary<BsonValue, BsonDocument>();
      foreach (var original in documents)
      {
        var updated = ConvertDocument(original);
        if (targets.TryGetValue(updated["_id"], out var other) && !other.Equals(updated))
          throw new InvalidOperationException($"Colisao de identificadores em {name}; nenhuma colecao foi modificada.");
        targets[updated["_id"]] = updated;
        if (!original.Equals(updated)) plans.Add((collection, original, updated));
      }
    }
    if (plans.Count == 0) return;

    var root = context.Configuration["Migrations:BackupDirectory"] ?? "data/backups";
    var directory = Path.Combine(root, "mongo-review-csuuid-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ", CultureInfo.InvariantCulture));
    Directory.CreateDirectory(directory);
    foreach (var (name, documents) in snapshots)
    {
      var path = Path.Combine(directory, name + ".jsonl");
      var contents = string.Join("\n", documents.Select(d => d.ToJson(new MongoDB.Bson.IO.JsonWriterSettings
        { OutputMode = MongoDB.Bson.IO.JsonOutputMode.CanonicalExtendedJson })));
      await File.WriteAllTextAsync(path, contents, new UTF8Encoding(false));
      if (await File.ReadAllTextAsync(path) != contents) throw new IOException("Falha ao conferir backup da migration.");
    }

    foreach (var (collection, original, updated) in plans)
    {
      if (original["_id"].Equals(updated["_id"]))
      {
        if ((await collection.ReplaceOneAsync(original, updated)).MatchedCount != 1)
          throw new InvalidOperationException("Registro mudou durante a migration; interromper os escritores antes de retomar.");
      }
      else
      {
        var existing = await collection.Find(new BsonDocument("_id", updated["_id"])).FirstOrDefaultAsync();
        if (existing is null) await collection.InsertOneAsync(updated);
        else if (!ConvertDocument(existing).Equals(updated))
          throw new InvalidOperationException("Destino CSUUID divergente; registro original preservado.");
        if ((await collection.DeleteOneAsync(original)).DeletedCount != 1)
          throw new InvalidOperationException("Registro original mudou; as duas versoes foram preservadas para verificacao.");
      }
    }
    foreach (var name in Collections)
    {
      var documents = await context.Database.GetCollection<BsonDocument>(name).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
      if (documents.Any(d => !Sort(d).Equals(ConvertDocument(d))))
        throw new InvalidOperationException($"Verificacao final falhou em {name}; manter escritores parados e conferir backup.");
      Console.WriteLine($"  [OK] {name}: {documents.Count} documento(s) BSON/CSUUID verificado(s).");
    }
    Console.WriteLine($"  [OK] {plans.Count} documento(s) normalizado(s). Backup: {directory}");
  }

  public static BsonDocument ConvertDocument(BsonDocument original)
  {
    var source = original.TryGetValue("payload", out var payload)
      ? payload is BsonString json ? BsonDocument.Parse(json.AsString) : throw new FormatException("Payload legado invalido.")
      : original;
    var result = Normalize(source).AsBsonDocument;
    foreach (var element in original.Where(e => e.Name != "payload"))
    {
      var key = FieldName(element.Name);
      var value = Normalize(element.Value, key);
      if (result.TryGetValue(key, out var prior) && IdFields.Contains(key) && !prior.Equals(value))
        throw new FormatException($"Referencia divergente entre payload e campo {key}.");
      result[key] = value;
    }
    result.Remove("hasSuggestion");
    return Sort(result);
  }

  private static string FieldName(string name) => name is "Id" or "id" ? "_id" : char.ToLowerInvariant(name[0]) + name[1..];

  private static BsonDocument Sort(BsonDocument value)
    => new(value.OrderBy(e => e.Name, StringComparer.Ordinal).Select(e => new BsonElement(e.Name, e.Value)));

  private static BsonValue Normalize(BsonValue value, string? key = null)
  {
    if (value is BsonDocument document)
      return Sort(new BsonDocument(document.Select(e => new BsonElement(FieldName(e.Name), Normalize(e.Value, FieldName(e.Name))))));
    if (value is BsonArray array) return new BsonArray(array.Select(v => Normalize(v)));
    if (value.IsBsonNull) return value;
    if (key is not null && IdFields.Contains(key))
    {
      if (key == "ownerUserId" && value is BsonString empty && string.IsNullOrWhiteSpace(empty.AsString)) return BsonNull.Value;
      var id = value switch
      {
        BsonString text => Guid.Parse(text.AsString),
        BsonBinaryData binary when binary.SubType == BsonBinarySubType.UuidLegacy => binary.ToGuid(GuidRepresentation.CSharpLegacy),
        BsonBinaryData binary when binary.SubType == BsonBinarySubType.UuidStandard => binary.ToGuid(GuidRepresentation.Standard),
        _ => throw new FormatException($"Identificador invalido no campo {key}.")
      };
      return new BsonBinaryData(id, GuidRepresentation.CSharpLegacy);
    }
    if (key is not null && DateFields.Contains(key) && value is BsonString date)
      return new BsonDateTime(DateTime.Parse(date.AsString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
    return value;
  }

  public Task DownAsync(IMongoMigrationContext context)
    => throw new NotSupportedException("Restaurar o backup conferido antes da migracao, com os escritores parados.");
}
