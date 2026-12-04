using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.Infrastructure.Tools;

/// <summary>
/// Leitura read-only da base do produto. Usa o MESMO <see cref="IMongoClient"/> do
/// orquestrador — os tenants e o `workflow-ai` vivem no mesmo cluster Atlas, entao
/// muda so o <c>GetDatabase</c>, sem segunda connection string.
///
/// A lista de databases permitidos e uma CONSTANTE de codigo, nao configuracao. O
/// cluster hospeda 27 databases de tenants; deixar a lista em appsettings tornaria
/// possivel ampliar o alcance editando um arquivo, sem passar por revisao. Ampliar
/// exige mexer aqui e ser revisado.
/// </summary>
public class ProductDatabaseReadService : IProductDatabaseReadService
{
  public async Task<string> ExplainQueryAsync(ProductExplainRequest request, CancellationToken ct = default)
  {
    var database = Resolve(request.Database);
    EnsureCollection(request.Collection);
    BsonDocument operation;
    if (request.PipelineJson is not null)
    {
      var verdict = AggregationStageGuard.Inspect(request.PipelineJson);
      if (verdict.Stages is null) throw new ArgumentException(verdict.RejectionReason);
      var original = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<BsonArray>(request.PipelineJson);
      operation = new BsonDocument { { "aggregate", request.Collection }, { "pipeline", original }, { "cursor", new BsonDocument() } };
    }
    else
    {
      operation = new BsonDocument { { "find", request.Collection }, { "filter", ParseFilter(request.FilterJson) } };
      if (request.SortJson is not null) operation.Add("sort", BsonDocument.Parse(request.SortJson));
      if (request.ProjectionJson is not null)
      {
        var projection = BsonDocument.Parse(request.ProjectionJson);
        var verdict = AggregationStageGuard.Inspect(new BsonArray { new BsonDocument("$project", projection) }.ToJson());
        if (!verdict.Allowed) throw new ArgumentException(verdict.RejectionReason);
        operation.Add("projection", projection);
      }
      if (request.Limit is > 0) operation.Add("limit", request.Limit.Value);
      if (request.Skip is >= 0) operation.Add("skip", request.Skip.Value);
    }
    if (request.CollationJson is not null) operation.Add("collation", BsonDocument.Parse(request.CollationJson));
    if (request.HintJson is not null) operation.Add("hint", BsonDocument.Parse(request.HintJson));
    operation.Add("maxTimeMS", request.ExecutionStats ? 15000 : 5000);
    var command = new BsonDocument { { "explain", operation }, { "verbosity", request.ExecutionStats ? "executionStats" : "queryPlanner" } };
    var result = await _client.GetDatabase(database).RunCommandAsync<BsonDocument>(command, cancellationToken: ct);
    return result.ToJson(new MongoDB.Bson.IO.JsonWriterSettings { OutputMode = MongoDB.Bson.IO.JsonOutputMode.RelaxedExtendedJson });
  }
  /// <summary>Tenant de desenvolvimento do PeopleBudget (RIC-229). Multi-tenant fica
  /// para uma atividade propria: exige resolver o tenant pelo projeto ativo.</summary>
  private const string DevelopmentTenantDatabase = "tenant0159a3f6aec1457ca9700341d88ce49a";

  /// <summary>Teto de documentos por consulta. `BudgetAllocation` tem mais de 800 mil
  /// documentos — sem teto, um `find` sem limite derruba a resposta e o contexto do
  /// modelo junto.</summary>
  private const int MaximumLimit = 200;

  private const int DefaultLimit = 20;

  /// <summary>
  /// Teto de tempo NO SERVIDOR. Cancelar do lado do cliente para a espera, mas deixa a
  /// consulta rodando no Mongo — numa colecao de 818 mil documentos isso e uma varredura
  /// que ninguem mais esta olhando. O <c>maxTimeMS</c> aborta na origem.
  /// </summary>
  private static readonly TimeSpan MaximumExecutionTime = TimeSpan.FromMinutes(2);

  private readonly IMongoClient _client;
  private readonly IReadOnlyList<string> _allowed;
  private readonly string _defaultDatabase;

  /// <summary>Leitura do tenant de desenvolvimento com o cliente do proprio orquestrador.</summary>
  public ProductDatabaseReadService(IMongoClient client)
    : this(client, [DevelopmentTenantDatabase], DevelopmentTenantDatabase)
  {
  }

  /// <summary>Leitura de um ambiente cadastrado: so os databases dos tenants mapeados, sem
  /// padrao — o tenant e sempre informado, para nunca cair no cliente errado.</summary>
  public ProductDatabaseReadService(IMongoClient client, IReadOnlyList<string> allowedDatabases, string? defaultDatabase)
  {
    _client = client;
    _allowed = allowedDatabases;
    _defaultDatabase = defaultDatabase ?? string.Empty;
  }

  public IReadOnlyList<string> AllowedDatabases => _allowed;

  public string DefaultDatabase => _defaultDatabase;

  public async Task<ProductDatabaseCollectionsResult> ListCollectionsAsync(
    string? database = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    var names = await _client.GetDatabase(target).ListCollectionNames().ToListAsync(ct);

    return new ProductDatabaseCollectionsResult(
      names.OrderBy(name => name, StringComparer.Ordinal).ToList(),
      new ProductDatabaseQuery(target, "list_collections"));
  }

  public async Task<ProductDatabaseFindResult> FindAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    string? projectionJson = null,
    string? sortJson = null,
    int? limit = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var effectiveLimit = Math.Clamp(limit ?? DefaultLimit, 1, MaximumLimit);
    var mongoCollection = _client.GetDatabase(target).GetCollection<BsonDocument>(collection);

    var find = mongoCollection.Find(
      ParseFilter(filterJson),
      new FindOptions { MaxTime = MaximumExecutionTime });

    if (!string.IsNullOrWhiteSpace(projectionJson))
      find = find.Project<BsonDocument>(BsonDocument.Parse(projectionJson));
    if (!string.IsNullOrWhiteSpace(sortJson))
      find = find.Sort(BsonDocument.Parse(sortJson));

    var documents = await find.Limit(effectiveLimit).ToListAsync(ct);

    return new ProductDatabaseFindResult(
      collection,
      documents.Select(document => document.ToString()).ToList(),
      new ProductDatabaseQuery(target, "find", collection, filterJson, projectionJson, sortJson, effectiveLimit),
      documents.Select(ToDisplayRow).ToList());
  }

  /// <summary>
  /// Versao LEGIVEL do documento, para exibir ao usuario de negocio.
  ///
  /// O <c>ToString()</c> de um BsonDocument devolve a sintaxe do shell — um `_id`
  /// vira <c>HexData(3, "...")</c>, que nao ajuda ninguem que pediu "o id". Aqui
  /// binario de Guid volta a ser Guid e data vira formato brasileiro.
  /// </summary>
  private static IReadOnlyDictionary<string, string> ToDisplayRow(BsonDocument document)
  {
    var row = new Dictionary<string, string>(StringComparer.Ordinal);

    foreach (var element in document.Elements)
      row[element.Name] = Display(element.Value);

    return row;
  }

  private static string Display(BsonValue value)
  {
    if (value.IsBsonNull)
      return string.Empty;

    if (value is BsonBinaryData binary)
      return TryGuid(binary, out var guid) ? guid.ToString() : binary.ToString();

    if (value.IsValidDateTime)
      return value.ToUniversalTime().ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    if (value.IsBoolean)
      return value.AsBoolean ? "sim" : "nao";

    return value.ToString() ?? string.Empty;
  }

  /// <summary>Guid gravado como BinData: o subtipo decide a representacao, e usar a
  /// errada devolve um Guid com os bytes trocados em vez de erro.</summary>
  private static bool TryGuid(BsonBinaryData binary, out Guid guid)
  {
    guid = Guid.Empty;

    try
    {
      guid = binary.SubType switch
      {
        BsonBinarySubType.UuidLegacy => binary.ToGuid(GuidRepresentation.CSharpLegacy),
        BsonBinarySubType.UuidStandard => binary.ToGuid(GuidRepresentation.Standard),
        _ => Guid.Empty
      };

      return guid != Guid.Empty;
    }
    catch (Exception)
    {
      return false;
    }
  }

  public async Task<ProductDatabaseCountResult> CountAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var count = await _client
      .GetDatabase(target)
      .GetCollection<BsonDocument>(collection)
      .CountDocumentsAsync(
        ParseFilter(filterJson),
        new CountOptions { MaxTime = MaximumExecutionTime },
        ct);

    return new ProductDatabaseCountResult(
      collection,
      count,
      new ProductDatabaseQuery(target, "count", collection, filterJson));
  }

  /// <inheritdoc />
  public async Task<ProductDatabaseAggregateResult> AggregateAsync(
    string collection,
    string pipelineJson,
    string? database = null,
    int? limit = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var verdict = AggregationStageGuard.Inspect(pipelineJson, limit);
    if (verdict.Stages is not { } stages)
      throw new ArgumentException(verdict.RejectionReason);

    var pipeline = PipelineDefinition<BsonDocument, BsonDocument>.Create(stages);

    var documents = await _client
      .GetDatabase(target)
      .GetCollection<BsonDocument>(collection)
      .Aggregate(pipeline, new AggregateOptions { MaxTime = MaximumExecutionTime }, ct)
      .ToListAsync(ct);

    var executed = new BsonArray(stages).ToJson();

    return new ProductDatabaseAggregateResult(
      collection,
      documents.Select(document => document.ToString()).ToList(),
      new ProductDatabaseQuery(target, "aggregate", collection, PipelineJson: executed),
      documents.Select(ToDisplayRow).ToList());
  }

  /// <inheritdoc />
  public async Task<ProductDatabaseExplainResult> ExplainAsync(
    string collection,
    string? database = null,
    string? filterJson = null,
    string? sortJson = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var find = new BsonDocument
    {
      { "find", collection },
      { "filter", ParseFilter(filterJson) },
      { "maxTimeMS", (long)MaximumExecutionTime.TotalMilliseconds }
    };

    if (!string.IsNullOrWhiteSpace(sortJson))
      find.Add("sort", BsonDocument.Parse(sortJson));

    var command = new BsonDocument
    {
      { "explain", find },
      { "verbosity", "executionStats" }
    };

    var raw = await _client
      .GetDatabase(target)
      .RunCommandAsync<BsonDocument>(command, cancellationToken: ct);

    var stats = raw.GetValue("executionStats", new BsonDocument()).AsBsonDocument;
    var work = ExplainWorkSummary.Summarize(raw);

    return new ProductDatabaseExplainResult(
      collection,
      work.Stage,
      work.IndexName,
      work.DocsExamined,
      work.Returned,
      stats.GetValue("executionTimeMillis", 0).ToInt32(),
      raw.ToJson(),
      new ProductDatabaseQuery(target, "explain", collection, filterJson, SortJson: sortJson));
  }

  /// <inheritdoc />
  public async Task<ProductDatabaseIndexesResult> GetIndexesAsync(
    string collection,
    string? database = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var mongoCollection = _client.GetDatabase(target).GetCollection<BsonDocument>(collection);

    var declared = await (await mongoCollection.Indexes.ListAsync(ct)).ToListAsync(ct);

    var usage = new Dictionary<string, long>(StringComparer.Ordinal);
    var usageDetails = new Dictionary<string, (DateTime? Since, string? Node)>(StringComparer.Ordinal);
    try
    {
      var stats = await mongoCollection
        .Aggregate<BsonDocument>(
          PipelineDefinition<BsonDocument, BsonDocument>.Create([new BsonDocument("$indexStats", new BsonDocument())]),
          new AggregateOptions { MaxTime = MaximumExecutionTime },
          ct)
        .ToListAsync(ct);

      foreach (var entry in stats)
      {
        usage[entry.GetValue("name", string.Empty).AsString] =
          entry.GetValue("accesses", new BsonDocument()).AsBsonDocument.GetValue("ops", 0L).ToInt64();
        var since = entry.GetValue("accesses", new BsonDocument()).AsBsonDocument.GetValue("since", BsonNull.Value);
        usageDetails[entry.GetValue("name", string.Empty).AsString] =
          (since.IsBsonDateTime ? since.ToUniversalTime() : null, entry.GetValue("host", BsonNull.Value).IsString ? entry["host"].AsString : null);
      }
    }
    catch (MongoCommandException)
    {
      usage.Clear();
    }

    var indexes = declared
      .Select(index =>
      {
        var name = index.GetValue("name", string.Empty).AsString;
        return new ProductDatabaseIndex(
          name,
          index.GetValue("key", new BsonDocument()).ToJson(),
          index.GetValue("unique", false).ToBoolean(),
          usage.TryGetValue(name, out var ops) ? ops : null,
          index.ToJson(), usageDetails.TryGetValue(name, out var details) ? details.Since : null,
          usageDetails.TryGetValue(name, out var node) ? node.Node : null);
      })
      .ToList();

    return new ProductDatabaseIndexesResult(
      collection, indexes, new ProductDatabaseQuery(target, "indexes", collection));
  }

  /// <inheritdoc />
  public async Task<ProductDatabaseStatsResult> GetStatsAsync(
    string collection,
    string? database = null,
    CancellationToken ct = default)
  {
    var target = Resolve(database);
    EnsureCollection(collection);

    var stats = await _client
      .GetDatabase(target)
      .RunCommandAsync<BsonDocument>(
        new BsonDocument { { "collStats", collection } },
        cancellationToken: ct);

    return new ProductDatabaseStatsResult(
      collection,
      stats.GetValue("count", 0L).ToInt64(),
      stats.GetValue("storageSize", 0L).ToInt64(),
      stats.GetValue("totalIndexSize", 0L).ToInt64(),
      stats.GetValue("nindexes", 0).ToInt32(),
      new ProductDatabaseQuery(target, "stats", collection));
  }

  /// <summary>Resolve e VALIDA o database. Nome fora da lista nao chega a abrir
  /// conexao; a mensagem cita o que e permitido para o erro ser acionavel.</summary>
  private string Resolve(string? database)
  {
    if (string.IsNullOrWhiteSpace(database))
      return string.IsNullOrEmpty(_defaultDatabase)
        ? throw new ArgumentException("Informe o tenant: este banco nao tem tenant padrao.")
        : _defaultDatabase;

    var match = _allowed.FirstOrDefault(
      allowed => string.Equals(allowed, database, StringComparison.OrdinalIgnoreCase));

    return match ?? throw new ArgumentException(_allowed.Count <= 3
      ? $"Database '{database}' nao esta liberado. Permitidos: {string.Join(", ", _allowed)}."
      : $"Database '{database}' nao esta liberado neste banco. Use product_db_list_tenants para ver os tenants.");
  }

  private static void EnsureCollection(string collection)
  {
    if (string.IsNullOrWhiteSpace(collection))
      throw new ArgumentException("O nome da colecao e obrigatorio.");
  }

  private static BsonDocument ParseFilter(string? filterJson)
  {
    var filter = string.IsNullOrWhiteSpace(filterJson) ? new BsonDocument() : BsonDocument.Parse(filterJson);
    var verdict = AggregationStageGuard.Inspect(new BsonArray { new BsonDocument("$match", filter) }.ToJson());
    if (!verdict.Allowed) throw new ArgumentException(verdict.RejectionReason);
    return filter;
  }
}
