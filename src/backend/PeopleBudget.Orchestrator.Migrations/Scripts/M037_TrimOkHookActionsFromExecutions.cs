using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Execucoes: tira de <c>executions.actions</c> os resultados de hook com status "ok".
///
/// Cada disparo de hook era embutido na execucao, e o hook "ok" dispara a cada tool call. A
/// execucao da RIC-282 chegou a 4.903 acoes (~1 MB), e cada novo disparo lia e regravava o
/// documento inteiro: o POST de hook-event estourava o timeout do hook, e as tools do gateway que
/// leem execucoes (<c>workflow_api_list_executions</c>, <c>get_execution</c>) falhavam. Daqui em
/// diante so aviso e bloqueio entram na execucao (o que a timeline da atividade mostra); a
/// telemetria completa ja esta em <c>hook_events</c>, que esta migration nao toca.
///
/// Idempotente: remove so o que ainda estiver la. Sem volta: o mesmo evento segue em hook_events.
/// </summary>
public class M037_TrimOkHookActionsFromExecutions : IMigration
{
  public string Version => "1.36.0";
  public string Name => "Execucoes: resultados de hook ok saem da execucao (ficam so em hook_events)";

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var executions = context.Database.GetCollection<BsonDocument>("executions");

    var okHook = new BsonDocument
    {
      { "actionType", "Hook" },
      { "status", new BsonRegularExpression("^\\s*ok\\s*$", "i") },
    };

    var result = await executions.UpdateManyAsync(
      Builders<BsonDocument>.Filter.ElemMatch<BsonDocument>("actions", okHook),
      Builders<BsonDocument>.Update.PullFilter<BsonDocument>("actions", okHook));

    Console.WriteLine(result.ModifiedCount == 0
      ? "  [SKIP] nenhuma execucao com resultado de hook ok embutido."
      : $"  [OK] {result.ModifiedCount} execucao(oes) sem os resultados de hook ok (seguem em hook_events).");
  }

  public Task DownAsync(IMongoMigrationContext context)
  {
    Console.WriteLine("  [SKIP] sem volta: os eventos removidos continuam em hook_events.");
    return Task.CompletedTask;
  }
}
