using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>Database do tenant para o executor; separado para o teste usar um Mongo local.</summary>
public interface IDbScriptDatabaseOpener
{
  Task<IMongoDatabase> OpenAsync(Guid projectId, string environment, string tenantDatabase, CancellationToken ct);
}

/// <summary>Abre pelo cadastro do ambiente do projeto (credencial do admin).</summary>
public sealed class ProductDbScriptDatabaseOpener(Tools.ProductDatabaseEnvironments environments) : IDbScriptDatabaseOpener
{
  public async Task<IMongoDatabase> OpenAsync(Guid projectId, string environment, string tenantDatabase, CancellationToken ct)
    => (await environments.OpenTenantDatabaseAsync(projectId, environment, tenantDatabase, ct)).Database;
}

/// <summary>
/// Executa uma execucao em fila, em background.
///
/// <list type="number">
/// <item>Conta o total de cada passo de agregacao (o mesmo pipeline com <c>$count</c>): e o
/// denominador da barra de progresso.</item>
/// <item>Le em lotes e grava o CSV em streaming. Num script de escrita, esse CSV e o backup do que
/// vai ser afetado, gerado tanto no dry-run quanto no apply.</item>
/// <item>Escritas: o dry-run so conta o que o filtro atinge; o apply grava.</item>
/// </list>
///
/// <para>O progresso vai para o banco a cada ponto percentual (no maximo 100 gravacoes), e e de
/// la que a tool <c>db_script_run_wait</c> e a tela leem.</para>
/// </summary>
public sealed class DbScriptExecutor(
  IDbScriptStore store,
  IDbScriptRunNotifier notifier,
  IDbScriptDatabaseOpener databases,
  ILogger<DbScriptExecutor> logger,
  IDatadogRumClient? datadog = null) : IDbScriptExecutor
{
  /// <summary>Teto de valores levados de um passo para o <c>$in</c> da escrita seguinte.</summary>
  public const int MaxStepValues = 100_000;
  private const int BatchSize = 1_000;
  private static readonly TimeSpan MaxStepTime = TimeSpan.FromHours(2);

  public async Task ExecuteAsync(Guid runId, CancellationToken ct)
  {
    var run = await store.GetRunAsync(runId, CancellationToken.None);
    if (run is null || run.Status != DbScriptRunStatuses.Queued) return;

    var progress = new ProgressTracker(store, notifier, run);
    try
    {
      var script = await store.GetAsync(run.ScriptId, ct)
        ?? throw new DomainException("O script foi removido depois do pedido.");
      if (script.Version != run.ScriptVersion)
        throw new DomainException($"O script foi editado depois do pedido (v{run.ScriptVersion} -> v{script.Version}). Peca de novo.");

      run = await progress.SaveAsync(run with { Status = DbScriptRunStatuses.Running, StartedAt = DateTime.UtcNow });

      if (script.IsDatadog)
      {
        if (datadog is null) throw new DomainException("Executor MCP Datadog indisponivel.");
        var definition = DatadogRumDefinition.Resolve(script.Steps.Single(), TypedParameters(script, run.Parameters));
        if (run.ReadWindow is { } window)
          definition = definition with { From = window.From, To = window.To };
        definition = definition.Until(run.CreatedAt);
        run = await progress.SaveAsync(run with { ReadWindow = new DbScriptReadWindow(definition.From, definition.To) });
        await datadog.EnsureReadyAsync(run.RequestedBy, run.ProjectId, ct);
        var file = await DatadogRumExport.WriteAsync(datadog, run, script.Steps.Single(), definition,
          total => progress.Start(total, false), () => progress.AdvanceAsync(script.Steps[0].Id, ct), ct);
        await progress.SaveAsync(progress.Current with { Files = [file] });
        await progress.FinishAsync(DbScriptRunStatuses.Succeeded, null);
        return;
      }

      var database = await databases.OpenAsync(run.ProjectId, run.Environment, run.TenantDatabase, ct);
      if (script.Writes)
        database = database.WithReadPreference(ReadPreference.Primary);

      var values = TypedParameters(script, run.Parameters);
      var aggregates = script.Steps.Where(s => s.Kind == DbScriptStepKinds.Aggregate).ToList();
      var writes = script.Steps.Where(s => DbScriptStepKinds.IsWrite(s.Kind)).ToList();
      var referenced = writes
        .SelectMany(s => DbScriptTemplate.StepReferences(DbScriptTemplate.Parse(s.Filter!, s.Id)))
        .GroupBy(r => r.Step).ToDictionary(g => g.Key, g => g.Select(r => r.Field).Distinct().ToList());

      var pipelines = aggregates.ToDictionary(s => s.Id,
        s => DbScriptTemplate.Resolve(DbScriptTemplate.Parse(s.Pipeline!, s.Id), values).AsBsonArray);
      long total = 0;
      foreach (var step in aggregates)
        total += await CountAsync(database, step, pipelines[step.Id], ct);
      progress.Start(total, writes.Count > 0);

      var stepValues = new Dictionary<string, Dictionary<string, BsonArray>>(StringComparer.Ordinal);
      var files = new List<DbScriptRunFile>();
      var multiple = aggregates.Count > 1;
      foreach (var step in aggregates)
      {
        var role = script.Writes ? "backup" : "extraction";
        var path = Path.Combine(run.OutputDirectory, FileName(run, step, multiple || script.Writes, role));
        referenced.TryGetValue(step.Id, out var fields);
        var collected = fields?.ToDictionary(f => f, _ => new BsonArray(), StringComparer.Ordinal);

        await using (var csv = new DbScriptCsvWriter(path, step.Columns))
        {
          var options = new AggregateOptions { AllowDiskUse = true, BatchSize = BatchSize, MaxTime = MaxStepTime };
          using var cursor = await database.GetCollection<BsonDocument>(step.Collection)
            .AggregateAsync<BsonDocument>(pipelines[step.Id].Select(s => s.AsBsonDocument).ToList(), options, ct);
          while (await cursor.MoveNextAsync(ct))
          {
            foreach (var document in cursor.Current)
            {
              await csv.WriteAsync(document);
              if (collected is not null) Collect(step.Id, document, collected);
              await progress.AdvanceAsync(step.Id, ct);
            }
          }
          files.Add(new DbScriptRunFile(step.Id, path, csv.Rows, role));
        }
        if (collected is not null) stepValues[step.Id] = collected;
        run = await progress.SaveAsync(progress.Current with { Files = files.ToList() });
      }

      var results = new List<DbScriptWriteResult>();
      var simulate = run.Mode != DbScriptRunModes.Apply;
      foreach (var step in writes)
      {
        ct.ThrowIfCancellationRequested();
        var filter = DbScriptTemplate.Resolve(DbScriptTemplate.Parse(step.Filter!, step.Id), values,
          (stepId, field) => stepValues.TryGetValue(stepId, out var byField) && byField.TryGetValue(field, out var list)
            ? list
            : throw new DomainException($"Passo '{step.Id}': valores de '{stepId}.{field}' indisponiveis.")).AsBsonDocument;
        var update = step.Update is null ? null : DbScriptTemplate.Resolve(DbScriptTemplate.Parse(step.Update, step.Id), values);
        results.Add(await WriteAsync(database, step, filter, update, simulate, ct));
        run = await progress.SaveAsync(progress.Current with { WriteResults = results.ToList() });
      }

      await progress.FinishAsync(DbScriptRunStatuses.Succeeded, null);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      await progress.FinishAsync(DbScriptRunStatuses.Cancelled, "Cancelada pelo usuario ou pela parada do servico.");
    }
    catch (Exception ex)
    {
      logger.LogWarning("Execucao de script {RunId} falhou: {Error}", runId, ex.GetType().Name);
      await progress.FinishAsync(DbScriptRunStatuses.Failed, SafeMessage(ex));
    }
  }

  private static async Task<long> CountAsync(IMongoDatabase database, DbScriptStep step, BsonArray pipeline, CancellationToken ct)
  {
    var stages = pipeline.Select(s => s.AsBsonDocument).Append(new BsonDocument("$count", "total")).ToList();
    var options = new AggregateOptions { AllowDiskUse = true, MaxTime = MaxStepTime };
    using var cursor = await database.GetCollection<BsonDocument>(step.Collection).AggregateAsync<BsonDocument>(stages, options, ct);
    var result = await cursor.FirstOrDefaultAsync(ct);
    return result?["total"].ToInt64() ?? 0;
  }

  private static async Task<DbScriptWriteResult> WriteAsync(
    IMongoDatabase database, DbScriptStep step, BsonDocument filter, BsonValue? update, bool simulate, CancellationToken ct)
  {
    var collection = database.GetCollection<BsonDocument>(step.Collection);
    if (simulate)
    {
      var matched = await collection.CountDocumentsAsync(filter, cancellationToken: ct);
      if (step.Kind == DbScriptStepKinds.UpdateOne) matched = Math.Min(matched, 1);
      return new DbScriptWriteResult(step.Id, step.Kind, matched, 0, 0, Simulated: true);
    }

    switch (step.Kind)
    {
      case DbScriptStepKinds.DeleteMany:
      {
        var deleted = await collection.DeleteManyAsync(filter, ct);
        return new DbScriptWriteResult(step.Id, step.Kind, deleted.DeletedCount, 0, deleted.DeletedCount, false);
      }
      case DbScriptStepKinds.UpdateMany:
      {
        var updated = await collection.UpdateManyAsync(filter, Update(update!), cancellationToken: ct);
        return new DbScriptWriteResult(step.Id, step.Kind, updated.MatchedCount, updated.ModifiedCount, 0, false);
      }
      case DbScriptStepKinds.UpdateOne:
      {
        var updated = await collection.UpdateOneAsync(filter, Update(update!), cancellationToken: ct);
        return new DbScriptWriteResult(step.Id, step.Kind, updated.MatchedCount, updated.ModifiedCount, 0, false);
      }
      default:
        throw new DomainException($"Passo '{step.Id}': tipo de escrita '{step.Kind}' nao suportado.");
    }
  }

  private static UpdateDefinition<BsonDocument> Update(BsonValue update) => update switch
  {
    BsonArray pipeline => new PipelineUpdateDefinition<BsonDocument>(
      new BsonDocumentStagePipelineDefinition<BsonDocument, BsonDocument>(pipeline.Select(s => s.AsBsonDocument))),
    BsonDocument document => new BsonDocumentUpdateDefinition<BsonDocument>(document),
    _ => throw new DomainException("Update invalido."),
  };

  private static void Collect(string stepId, BsonDocument document, Dictionary<string, BsonArray> collected)
  {
    foreach (var (field, list) in collected)
    {
      var value = DbScriptCsvWriter.Lookup(document, field);
      if (value.IsBsonNull) continue;
      if (list.Count >= MaxStepValues)
        throw new DomainException($"O passo '{stepId}' selecionou mais de {MaxStepValues} valores de '{field}'. "
          + "Restrinja a selecao (por exemplo, por SimulationManagementId) e rode de novo.");
      list.Add(value);
    }
  }

  internal static IReadOnlyDictionary<string, BsonValue> TypedParameters(DbScript script, IReadOnlyDictionary<string, string> canonical)
  {
    var values = new Dictionary<string, BsonValue>(StringComparer.Ordinal);
    foreach (var parameter in script.Parameters)
      if (canonical.TryGetValue(parameter.Name, out var json))
      {
        using var document = JsonDocument.Parse(json);
        values[parameter.Name] = DbScriptTemplate.Convert(parameter, document.RootElement).Value;
      }
    return values;
  }

  /// <summary><c>{script}-{ambiente}-{tenant}-{data}.csv</c>; com mais de um arquivo, o passo
  /// entra no nome, e o backup da escrita leva o sufixo <c>backup</c>.</summary>
  internal static string FileName(DbScriptRun run, DbScriptStep step, bool withStep, string role)
  {
    var stamp = (run.StartedAt ?? DateTime.UtcNow).ToLocalTime().ToString("yyyyMMdd-HHmmss");
    var parts = new List<string> { run.ScriptKey, run.Environment, run.Tenant, stamp };
    if (run.Mode != DbScriptRunModes.Extract) parts.Add(run.Mode);
    if (role == "backup") parts.Add("backup");
    if (withStep) parts.Add(step.Id);
    return Sanitize(string.Join("-", parts)) + ".csv";
  }

  private static string Sanitize(string name)
  {
    var invalid = Path.GetInvalidFileNameChars().Concat([' ', '/', '\\']).ToHashSet();
    var builder = new StringBuilder(name.Length);
    foreach (var c in name) builder.Append(invalid.Contains(c) ? '_' : c);
    return builder.ToString();
  }

  /// <summary>Mensagem sem a connection string: o driver pode repetir a URL inteira no texto.</summary>
  private static string SafeMessage(Exception ex) => ex switch
  {
    DomainException or ArgumentException => ex.Message,
    MongoCommandException command => $"O banco recusou o comando: {command.CodeName} ({command.Code}).",
    MongoExecutionTimeoutException => "A consulta passou do tempo maximo.",
    TimeoutException => "O cluster nao respondeu a tempo.",
    IOException or UnauthorizedAccessException => $"Falha ao gravar o arquivo: {ex.Message}",
    _ => $"Falha na execucao ({ex.GetType().Name}).",
  };

  /// <summary>Andamento da execucao: persiste a cada ponto percentual e no fim.</summary>
  private sealed class ProgressTracker(IDbScriptStore store, IDbScriptRunNotifier notifier, DbScriptRun run)
  {
    private long _total;
    private long _processed;
    private int _ceiling = 100;
    private int _lastPercent = -1;

    public DbScriptRun Current { get; private set; } = run;

    public void Start(long total, bool hasWrites)
    {
      _total = total;
      _ceiling = hasWrites ? 95 : 100;
    }

    public async Task AdvanceAsync(string stepId, CancellationToken ct)
    {
      _processed++;
      var percent = _total == 0 ? 0 : (int)Math.Min(_ceiling - 1, _processed * _ceiling / _total);
      if (percent == _lastPercent) return;
      _lastPercent = percent;
      await SaveAsync(Current with { Progress = new DbScriptRunProgress(percent, _processed, Math.Max(_total, _processed), stepId) });
      ct.ThrowIfCancellationRequested();
    }

    public async Task<DbScriptRun> SaveAsync(DbScriptRun updated)
    {
      Current = updated;
      await store.ReplaceRunAsync(updated, CancellationToken.None);
      await notifier.RunChangedAsync(updated, CancellationToken.None);
      return updated;
    }

    public Task FinishAsync(string status, string? error)
      => SaveAsync(Current with
      {
        Status = status,
        Error = error,
        FinishedAt = DateTime.UtcNow,
        Progress = status == DbScriptRunStatuses.Succeeded
          ? new DbScriptRunProgress(100, _processed, Math.Max(_total, _processed), null)
          : new DbScriptRunProgress(_total == 0 ? 0 : (int)Math.Min(_ceiling - 1, _processed * _ceiling / _total),
            _processed, Math.Max(_total, _processed), Current.Progress.StepId),
      });
  }
}
