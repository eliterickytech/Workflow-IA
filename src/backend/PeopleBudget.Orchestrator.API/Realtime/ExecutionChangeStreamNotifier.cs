using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Empurra para o SignalR toda mudanca na collection de execucoes, observando o banco (RIC-119).
///
/// Existe porque a execucao passou a ser conduzida por um PROCESSO SEPARADO: o decorator de
/// repositorio so notifica dentro do processo que gravou, e no worker o notificador registrado e
/// o nulo. Sem isto, nada que o worker faz chega a tela em tempo real.
///
/// Observar o banco, em vez de o worker avisar a API, faz QUALQUER escritor gerar tempo real de
/// graca — worker, API e os hooks do modelo B — sem que o worker precise conhecer a API.
///
/// Exige replica set (o Atlas e). Onde nao houver, o servico se desliga sozinho e a tela cai no
/// polling, que continua funcionando.
/// </summary>
public sealed class ExecutionChangeStreamNotifier : BackgroundService
{
  private readonly IServiceScopeFactory _scopes;
  private readonly ILogger<ExecutionChangeStreamNotifier> _logger;

  /// <summary>
  /// Resolve por escopo: o banco e o notificador sao scoped e este servico e singleton — injeta-los
  /// direto seria dependencia cativa, e a validacao do container derruba a API no boot.
  /// </summary>
  public ExecutionChangeStreamNotifier(
    IServiceScopeFactory scopes,
    ILogger<ExecutionChangeStreamNotifier> logger)
  {
    _scopes = scopes;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using var rootScope = _scopes.CreateScope();
    var database = rootScope.ServiceProvider.GetRequiredService<IMongoDatabase>();
    var collection = database.GetCollection<WorkflowExecution>("executions");

    var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<WorkflowExecution>>()
      .Match(change =>
        change.OperationType == ChangeStreamOperationType.Insert
        || change.OperationType == ChangeStreamOperationType.Update
        || change.OperationType == ChangeStreamOperationType.Replace);

    var options = new ChangeStreamOptions
    {
      FullDocument = ChangeStreamFullDocumentOption.UpdateLookup,
    };

    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        using var cursor = await collection.WatchAsync(pipeline, options, stoppingToken);
        _logger.LogInformation("Change stream de execucoes ativo; tempo real cobre tambem o worker.");

        await cursor.ForEachAsync(async change =>
        {
          if (change.FullDocument is null) return;

          var eventType = change.OperationType == ChangeStreamOperationType.Insert
            ? "ExecutionStarted"
            : "ExecutionChanged";

          using var scope = _scopes.CreateScope();
          var notifier = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();
          await notifier.ExecutionChangedAsync(
            eventType, change.FullDocument.ToSummaryDto(), stoppingToken);
        }, stoppingToken);
      }
      catch (OperationCanceledException)
      {
        return;
      }
      catch (MongoCommandException ex)
      {
        _logger.LogWarning(ex,
          "Change stream indisponivel (o servidor provavelmente nao e replica set). " +
          "Tempo real do worker fica desligado e a tela segue pelo polling.");
        return;
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex, "Change stream de execucoes caiu; reconectando em 5s.");
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
      }
    }
  }
}
