using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoWorkflowExecutionRepository : IWorkflowExecutionRepository
{
  private const int DefaultPageSize = 20;
  private const int MaxPageSize = 200;

  private readonly IMongoCollection<WorkflowExecution> _collection;
  private readonly IDomainEventDispatcher _events;

  public MongoWorkflowExecutionRepository(IMongoDatabase database, IDomainEventDispatcher events)
  {
    _collection = database.GetCollection<WorkflowExecution>("executions");
    _events = events;
  }

  /// <summary>
  /// Reivindica a proxima execucao da fila em duas fases: a EXCLUSAO MUTUA no banco e a REGRA
  /// DE DOMINIO no aggregate.
  ///
  /// <para>A exclusao mutua tem de ser uma operacao atomica do banco — dois workers competindo
  /// pela mesma fila nao podem sair os dois com a mesma execucao. Isso o
  /// <c>FindOneAndUpdate</c> resolve. O que ele nao resolve e <b>o que muda quando a posse e
  /// ganha</b>, porque parte disso depende do estado do proprio aggregate.</para>
  ///
  /// <para><b>O caso concreto e o inicio da execucao.</b> <c>Enqueue</c> grava
  /// <c>StartedAt</c> junto com <c>QueuedAt</c>, e so a primeira posse sabe corrigi-lo para o
  /// instante da reivindicacao: tempo de fila nao e tempo de trabalho, mas ao RETOMAR depois de
  /// um gate o inicio original precisa ser preservado. Essa regra existe em
  /// <see cref="WorkflowExecution.TryClaim"/> — e antes desta correcao ela nunca era executada,
  /// porque o claim mudava o status por filtro sem materializar o aggregate. O resultado media
  /// fila como trabalho: execucoes reais apareceram com 3h01 onde foram 1h26, e com 5min36
  /// onde foram 43 segundos.</para>
  ///
  /// <para>Por isso o <c>ReturnDocument.Before</c>: o documento devolvido ainda esta
  /// <c>Pending</c> e sem dono, que e a pre-condicao de <c>TryClaim</c>. A fase 1 ja gravou
  /// status e posse, entao nao existe janela em que a execucao fique sem dono nem estado
  /// intermediario invalido; a fase 3 apenas alinha o campo que a fase 1 nao tinha como
  /// calcular. <b>Se a fase 3 falhar, o inicio fica inflado — o comportamento anterior — e
  /// nada mais quebra.</b></para>
  /// </summary>
  /// <param name="owner">Identificacao do worker que reivindica.</param>
  /// <param name="now">Instante da reivindicacao.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>A execucao reivindicada com os eventos de dominio acumulados, ou null quando a fila esta vazia.</returns>
  public async Task<WorkflowExecution?> TryClaimNextQueuedAsync(
    string owner, DateTime now, CancellationToken ct = default, string? machineName = null)
  {
    if (string.IsNullOrWhiteSpace(owner))
      throw new ArgumentException("Owner obrigatorio.", nameof(owner));

    var utc = now.ToUniversalTime();

    var filter = Builders<WorkflowExecution>.Filter.And(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Status, EExecutionStatus.Pending),
      Builders<WorkflowExecution>.Filter.Or(
        Builders<WorkflowExecution>.Filter.Eq(e => e.Driver, EExecutionDriver.Worker),
        Builders<WorkflowExecution>.Filter.And(
          Builders<WorkflowExecution>.Filter.Eq(e => e.Driver, EExecutionDriver.LocalWorker),
          Builders<WorkflowExecution>.Filter.Eq(e => e.TargetMachineName, (machineName ?? Environment.MachineName).ToUpperInvariant()),
          Builders<WorkflowExecution>.Filter.Eq(e => e.TargetProcessUser, $"{Environment.UserDomainName}\\{Environment.UserName}".ToUpperInvariant()))),
      Builders<WorkflowExecution>.Filter.Eq(e => e.ClaimedBy, null));

    var update = Builders<WorkflowExecution>.Update
      .Set(e => e.Status, EExecutionStatus.Running)
      .Set(e => e.ClaimedBy, owner.Trim())
      .Set(e => e.ClaimedAt, utc)
      .Set(e => e.ClaimHeartbeatAt, utc);

    var options = new FindOneAndUpdateOptions<WorkflowExecution>
    {
      Sort = Builders<WorkflowExecution>.Sort.Ascending(e => e.QueuedAt),
      ReturnDocument = ReturnDocument.Before,
    };

    var claimed = await _collection.FindOneAndUpdateAsync(filter, update, options, ct);
    if (claimed is null)
      return null;

    if (!claimed.TryClaim(owner, now))
      return await GetByIdAsync(claimed.Id, ct);

    await _collection.UpdateOneAsync(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Id, claimed.Id),
      Builders<WorkflowExecution>.Update.Set(e => e.StartedAt, claimed.StartedAt),
      cancellationToken: ct);

    return claimed;
  }

  /// <inheritdoc />
  public async Task<WorkflowExecution?> FindOpenByActivityAsync(
    Guid activityId, CancellationToken ct = default)
  {
    var openStatuses = new[]
    {
      EExecutionStatus.Pending,
      EExecutionStatus.Running,
      EExecutionStatus.AwaitingApproval,
    };

    var filter = Builders<WorkflowExecution>.Filter.And(
      Builders<WorkflowExecution>.Filter.Eq(e => e.ActivityId, activityId),
      Builders<WorkflowExecution>.Filter.In(e => e.Status, openStatuses));

    return await _collection
      .Find(filter)
      .SortByDescending(e => e.StartedAt)
      .FirstOrDefaultAsync(ct);
  }

  /// <inheritdoc />
  public async Task<bool> IsCancellationRequestedAsync(Guid executionId, CancellationToken ct = default)
  {
    var stillThere = await _collection
      .Find(Builders<WorkflowExecution>.Filter.Eq(e => e.Id, executionId))
      .Project(Builders<WorkflowExecution>.Projection.Include(e => e.Status))
      .Limit(1)
      .FirstOrDefaultAsync(ct);

    if (stillThere is null)
      return true;

    return stillThere.TryGetValue("status", out var status)
      && status.ToInt32() == (int)EExecutionStatus.Cancelled;
  }

  /// <inheritdoc />
  public async Task<bool> TouchClaimAsync(
    Guid executionId, string owner, DateTime now, CancellationToken ct = default, string? machineName = null)
  {
    var filter = Builders<WorkflowExecution>.Filter.And(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Id, executionId),
      Builders<WorkflowExecution>.Filter.Eq(e => e.ClaimedBy, owner));

    var update = Builders<WorkflowExecution>.Update
      .Set(e => e.ClaimHeartbeatAt, now.ToUniversalTime());

    var result = await _collection.UpdateOneAsync(filter, update, cancellationToken: ct);
    return result.MatchedCount > 0;
  }

  /// <inheritdoc />
  public async Task<IReadOnlyList<WorkflowExecution>> ListExpiredClaimsAsync(
    DateTime now, TimeSpan maxSilence, CancellationToken ct = default)
  {
    var deadline = now.ToUniversalTime() - maxSilence;

    var filter = Builders<WorkflowExecution>.Filter.And(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Status, EExecutionStatus.Running),
      Builders<WorkflowExecution>.Filter.Or(
        Builders<WorkflowExecution>.Filter.Eq(e => e.Driver, EExecutionDriver.Worker),
        Builders<WorkflowExecution>.Filter.And(
          Builders<WorkflowExecution>.Filter.Eq(e => e.Driver, EExecutionDriver.LocalWorker),
          Builders<WorkflowExecution>.Filter.Eq(e => e.TargetMachineName, Environment.MachineName.ToUpperInvariant()),
          Builders<WorkflowExecution>.Filter.Eq(e => e.TargetProcessUser, $"{Environment.UserDomainName}\\{Environment.UserName}".ToUpperInvariant()))),
      Builders<WorkflowExecution>.Filter.Ne(e => e.ClaimHeartbeatAt, null),
      Builders<WorkflowExecution>.Filter.Lt(e => e.ClaimHeartbeatAt, deadline));

    return await _collection.Find(filter).ToListAsync(ct);
  }

  public async Task AddAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    try { await _collection.InsertOneAsync(execution, cancellationToken: ct); }
    catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
    { throw new Domain.Exceptions.DuplicateExecutionException(); }
    await _events.DispatchAsync(execution, ct);
  }

  /// <summary>
  /// Grava a execucao — SEM ressuscitar o que foi cancelado (RIC-227, Frente 6).
  ///
  /// <para>Quem executa carrega o aggregate em memoria e o regrava inteiro a cada passo. Se
  /// alguem cancela nesse meio tempo, a gravacao seguinte devolve o status antigo por cima:
  /// medido em 04/08, o cancelamento foi aceito pela API e segundos depois o documento estava
  /// "Em andamento" de novo, com o motivo apagado. A vigilancia por heartbeat sozinha nao
  /// resolve — ela olha a cada 30s e perde a corrida.</para>
  ///
  /// <para>A condicao na escrita fecha a janela: cancelamento e decisao de fora, e quem esta
  /// dentro do passo nao pode desfaze-la. Os demais estados terminais seguem graváveis, porque
  /// e o proprio worker quem os escreve ao concluir.</para>
  /// </summary>
  public async Task UpdateAsync(WorkflowExecution execution, CancellationToken ct = default)
  {
    var revision = execution.PersistenceRevision;
    var b = Builders<WorkflowExecution>.Filter;
    var sameRevision = revision == 0
      ? b.Or(b.Eq(e => e.PersistenceRevision, 0), b.Exists("persistenceRevision", false))
      : b.Eq(e => e.PersistenceRevision, revision);
    var notCancelledByOthers = Builders<WorkflowExecution>.Filter.And(
      Builders<WorkflowExecution>.Filter.Eq(e => e.Id, execution.Id),
      Builders<WorkflowExecution>.Filter.Ne(e => e.Status, EExecutionStatus.Cancelled), sameRevision);

    execution.SetPersistenceRevision(revision + 1);
    ReplaceOneResult result;
    try
    {
      result = await _collection.ReplaceOneAsync(notCancelledByOthers, execution, new ReplaceOptions { IsUpsert = false }, ct);
    }
    catch
    {
      execution.SetPersistenceRevision(revision);
      throw;
    }
    if (result.MatchedCount == 0)
    {
      execution.SetPersistenceRevision(revision);
      if (await _collection.Find(b.Eq(e => e.Id, execution.Id) & b.Ne(e => e.Status, EExecutionStatus.Cancelled)).AnyAsync(ct))
        throw new Domain.Exceptions.DomainException("A execucao recebeu outra atualizacao. Atualize a tela antes de decidir; nenhuma aprovacao concorrente foi sobrescrita.");
      return;
    }

    await _events.DispatchAsync(execution, ct);
  }

  public async Task<WorkflowExecution?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    return await _collection
      .Find(e => e.Id == id)
      .FirstOrDefaultAsync(ct);
  }

  public async Task<(IReadOnlyList<WorkflowExecution> Items, int Total)> ListAsync(
    EExecutionStatus? status,
    string? workflow,
    string? issue,
    DateTime? from,
    DateTime? to,
    int page,
    int pageSize,
    string? ownerUserId = null,
    Guid? activityId = null,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default,
    bool latestPerActivity = false)
  {
    var builder = Builders<WorkflowExecution>.Filter;
    var filters = new List<FilterDefinition<WorkflowExecution>>();

    if (allowedProjectIds is not null)
      filters.Add(builder.In(x => x.ProjectId, allowedProjectIds.Select(g => (Guid?)g)));

    if (!string.IsNullOrWhiteSpace(ownerUserId))
      filters.Add(builder.Eq(x => x.OwnerUserId, ownerUserId));

    if (status.HasValue)
      filters.Add(builder.Eq(x => x.Status, status.Value));

    if (!string.IsNullOrWhiteSpace(workflow))
      filters.Add(builder.Eq(x => x.WorkflowName, workflow.Trim()));

    if (activityId.HasValue && activityId.Value != Guid.Empty)
      filters.Add(builder.Eq(x => x.ActivityId, activityId.Value));
    else if (!string.IsNullOrWhiteSpace(issue))
      filters.Add(builder.Regex(x => x.ActivityName,
        new MongoDB.Bson.BsonRegularExpression("^" + System.Text.RegularExpressions.Regex.Escape(issue.Trim()), "i")));

    if (from.HasValue)
      filters.Add(builder.Gte(x => x.StartedAt, from.Value.ToUniversalTime()));

    if (to.HasValue)
      filters.Add(builder.Lte(x => x.StartedAt, to.Value.ToUniversalTime()));

    var combined = filters.Count > 0 ? builder.And(filters) : builder.Empty;

    var safePage = page < 1 ? 1 : page;
    var safeSize = pageSize < 1 ? DefaultPageSize : (pageSize > MaxPageSize ? MaxPageSize : pageSize);

    if (latestPerActivity)
    {
      var result = await _collection.Aggregate()
        .Match(combined)
        .Sort(Builders<WorkflowExecution>.Sort.Descending(x => x.StartedAt).Descending(x => x.Id))
        .AppendStage<BsonDocument>(new BsonDocument("$group", new BsonDocument
        {
          { "_id", new BsonDocument
            {
              { "project", "$projectId" },
              { "activity", new BsonDocument("$ifNull", new BsonArray { "$activityId", "$_id" }) }
            }
          },
          { "execution", new BsonDocument("$first", "$$ROOT") }
        }))
        .AppendStage<BsonDocument>(new BsonDocument("$replaceRoot", new BsonDocument("newRoot", "$execution")))
        .AppendStage<BsonDocument>(new BsonDocument("$sort", new BsonDocument { { "startedAt", -1 }, { "_id", -1 } }))
        .AppendStage<BsonDocument>(new BsonDocument("$facet", new BsonDocument
        {
          { "total", new BsonArray { new BsonDocument("$count", "count") } },
          { "items", new BsonArray
            {
              new BsonDocument("$skip", (safePage - 1) * safeSize),
              new BsonDocument("$limit", safeSize)
            }
          }
        }))
        .SingleAsync(ct);
      var count = result["total"].AsBsonArray;
      var rows = result["items"].AsBsonArray
        .Select(row => BsonSerializer.Deserialize<WorkflowExecution>(row.AsBsonDocument)).ToList();
      return (rows, count.Count == 0 ? 0 : count[0]["count"].ToInt32());
    }

    var total = (int)await _collection.CountDocumentsAsync(combined, cancellationToken: ct);
    var items = await _collection
      .Find(combined)
      .SortByDescending(x => x.StartedAt)
      .Skip((safePage - 1) * safeSize)
      .Limit(safeSize)
      .ToListAsync(ct);

    return (items, total);
  }

  public async Task<IReadOnlyList<WorkflowExecution>> GetForMetricsAsync(
    DateTime from,
    DateTime to,
    string? ownerUserId = null,
    IReadOnlyCollection<Guid>? activityIds = null,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default)
  {
    var builder = Builders<WorkflowExecution>.Filter;
    var filters = new List<FilterDefinition<WorkflowExecution>>
    {
      builder.Gte(x => x.StartedAt, from.ToUniversalTime()),
      builder.Lte(x => x.StartedAt, to.ToUniversalTime()),
    };

    if (!string.IsNullOrWhiteSpace(ownerUserId))
      filters.Add(builder.Eq(x => x.OwnerUserId, ownerUserId));

    if (activityIds is not null)
      filters.Add(builder.In(x => x.ActivityId, activityIds.Select(id => (Guid?)id)));

    if (allowedProjectIds is not null)
      filters.Add(builder.In(x => x.ProjectId, allowedProjectIds.Select(id => (Guid?)id)));

    return await _collection
      .Find(builder.And(filters))
      .SortByDescending(x => x.StartedAt)
      .ToListAsync(ct);
  }

  /// <summary>
  /// Soma, no banco, tokens e custo de todas as execucoes de cada atividade, e conta as etapas
  /// com custo nao reportado, tokens nao medidos e tokens estimados.
  ///
  /// <para><c>totalCostUsd</c> e <c>costUsd</c> sao gravados como TEXTO (serializer padrao de
  /// <c>decimal</c> do driver), por isso o <c>$convert</c> para decimal antes do <c>$sum</c>:
  /// somar o texto daria zero sem erro nenhum.</para>
  ///
  /// <para>O <c>$match</c> por <c>activityId</c> usa o indice da colecao e o <c>$project</c> corta
  /// o documento antes do <c>$group</c>: so os totais e tres contagens saem de cada execucao, sem
  /// trazer stepRuns, acoes e artefatos para a memoria da API.</para>
  /// </summary>
  /// <param name="activityIds">Atividades a somar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Consumo por atividade; atividade sem execucao fica de fora.</returns>
  public async Task<IReadOnlyDictionary<Guid, ActivityUsageSummary>> GetUsageByActivitiesAsync(
    IReadOnlyCollection<Guid> activityIds, CancellationToken ct = default)
  {
    var ids = activityIds.Where(id => id != Guid.Empty).Distinct().ToList();
    if (ids.Count == 0) return new Dictionary<Guid, ActivityUsageSummary>();

    var match = Builders<WorkflowExecution>.Filter.In(e => e.ActivityId, ids.Select(id => (Guid?)id));

    var results = await _collection
      .Aggregate()
      .Match(match)
      .Project(new BsonDocument
      {
        { "activityId", 1 },
        { "tokens", new BsonDocument("$ifNull", new BsonArray { "$totalTokens", 0 }) },
        { "cost", ToDecimal("$totalCostUsd") },
        { "costNotReported", CountStepRuns(new BsonDocument("$eq", new BsonArray { "$$r.costReported", false })) },
        { "notMeasured", CountStepRuns(new BsonDocument("$eq", new BsonArray { "$$r.tokensNotMeasured", true })) },
        { "estimated", CountStepRuns(new BsonDocument("$eq", new BsonArray { "$$r.tokensEstimated", true })) },
      })
      .Group(new BsonDocument
      {
        { "_id", "$activityId" },
        { "executions", new BsonDocument("$sum", 1) },
        { "tokens", new BsonDocument("$sum", new BsonDocument("$toLong", "$tokens")) },
        { "cost", new BsonDocument("$sum", "$cost") },
        { "costNotReported", new BsonDocument("$sum", "$costNotReported") },
        { "notMeasured", new BsonDocument("$sum", "$notMeasured") },
        { "estimated", new BsonDocument("$sum", "$estimated") },
      })
      .ToListAsync(ct);

    var summaries = new Dictionary<Guid, ActivityUsageSummary>();
    foreach (var doc in results)
    {
      if (doc["_id"] is not BsonBinaryData binary) continue;
      var activityId = binary.SubType == BsonBinarySubType.UuidLegacy
        ? binary.ToGuid(GuidRepresentation.CSharpLegacy)
        : binary.ToGuid();

      summaries[activityId] = new ActivityUsageSummary(
        activityId,
        doc["executions"].ToInt32(),
        doc["tokens"].ToInt64(),
        doc["cost"].IsDecimal128 ? Decimal128.ToDecimal(doc["cost"].AsDecimal128) : (decimal)doc["cost"].ToDouble(),
        doc["costNotReported"].ToInt32(),
        doc["notMeasured"].ToInt32(),
        doc["estimated"].ToInt32());
    }
    return summaries;
  }

  /// <summary>Converte o campo (texto, numero ou ausente) para decimal; o que nao converte vale zero.</summary>
  /// <param name="field">Caminho do campo, ex.: <c>$totalCostUsd</c>.</param>
  private static BsonDocument ToDecimal(string field)
    => new("$convert", new BsonDocument
    {
      { "input", field },
      { "to", "decimal" },
      { "onError", new BsonDecimal128(0m) },
      { "onNull", new BsonDecimal128(0m) },
    });

  /// <summary>Conta os stepRuns que atendem a condicao (variavel <c>$$r</c>).</summary>
  /// <param name="condition">Condicao sobre <c>$$r</c>.</param>
  private static BsonDocument CountStepRuns(BsonDocument condition)
    => new("$size", new BsonDocument("$filter", new BsonDocument
    {
      { "input", new BsonDocument("$ifNull", new BsonArray { "$stepRuns", new BsonArray() }) },
      { "as", "r" },
      { "cond", condition },
    }));
}
