using PeopleBudget.Orchestrator.TestCommon;
using MongoDB.Bson;
using Mongo2Go;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

/// <summary>
/// Selecao da readocao contra um Mongo real (RIC-119, T05). A readocao encerra execucao cujo
/// dono morreu, mas nao pode encostar em duas coisas: no gate HITL, que e espera legitima e nao
/// abandono (R-03), e na execucao de CLI externa (modelo B), que esta viva e reporta por hooks
/// (R-02). Uma falha silenciosa aqui mata orquestracao legitima — por isso o teste e contra
/// Mongo, e nao contra substituto.
/// </summary>
public class ExecutionReadoptionTests : IAsyncLifetime
{
  private MongoDbRunner _runner = default!;
  private IMongoDatabase _database = default!;
  private MongoWorkflowExecutionRepository _repository = default!;

  private static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(2);

  public Task InitializeAsync()
  {
    MongoClassMapRegistration.Register();
    _runner = MongoDbRunner.Start();
    _database = new MongoClient(_runner.ConnectionString)
      .GetDatabase($"readoption-tests-{Guid.NewGuid():N}");
    _repository = new MongoWorkflowExecutionRepository(_database, new NoOpDomainEventDispatcher());
    return Task.CompletedTask;
  }

  public Task DisposeAsync()
  {
    _runner.Dispose();
    return Task.CompletedTask;
  }

  private static WorkflowExecution Queued(string activity = "DRH-1 - T")
    => WorkflowExecution.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S", activity, "contexto", new List<string>());

  [Fact]
  public async Task Orfa_ComSinalDeVidaVencido_EhSelecionada()
  {
    var execution = Queued();
    var claimedLongAgo = DateTime.UtcNow - TimeSpan.FromMinutes(30);
    execution.TryClaim("worker-morto", claimedLongAgo);
    await _repository.AddAsync(execution);

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence);

    Assert.Contains(expired, e => e.Id == execution.Id);
  }

  [Fact]
  public async Task ComSinalDeVidaRecente_NaoEhSelecionada()
  {
    var execution = Queued();
    execution.TryClaim("worker-vivo", DateTime.UtcNow);
    await _repository.AddAsync(execution);

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence);

    Assert.DoesNotContain(expired, e => e.Id == execution.Id);
  }

  [Fact]
  public async Task Gate_AguardandoAprovacao_NaoEhSelecionado()
  {
    var execution = Queued();
    execution.TryClaim("worker", DateTime.UtcNow - TimeSpan.FromMinutes(30));
    execution.AwaitApproval("aguardando decisao humana");
    await _repository.AddAsync(execution);

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence);

    Assert.DoesNotContain(expired, e => e.Id == execution.Id);
  }

  [Fact]
  public async Task ModeloB_CliExternaRodando_NaoEhSelecionada()
  {
    var externalId = Guid.NewGuid();
    var raw = new BsonDocument
    {
      ["_id"] = new BsonBinaryData(externalId, GuidRepresentation.CSharpLegacy),
      ["statusId"] = new BsonBinaryData(ExecutionStatusCatalog.RunningId, GuidRepresentation.CSharpLegacy),
      ["driver"] = (int)EExecutionDriver.ExternalCli,
      ["claimedBy"] = "cli-externa",
      ["claimHeartbeatAt"] = DateTime.UtcNow - TimeSpan.FromHours(2),
    };
    await _database.GetCollection<BsonDocument>("executions").InsertOneAsync(raw);

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence);

    Assert.DoesNotContain(expired, e => e.Id == externalId);
  }

  [Fact]
  public async Task EncerrarOrfa_PersisteFalhaPorInterrupcao()
  {
    var execution = Queued();
    execution.TryClaim("worker-morto", DateTime.UtcNow - TimeSpan.FromMinutes(30));
    await _repository.AddAsync(execution);

    var orphan = (await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence))
      .Single(e => e.Id == execution.Id);
    orphan.FailByInterruption("dono parou de responder", DateTime.UtcNow);
    await _repository.UpdateAsync(orphan);

    var reloaded = await _repository.GetByIdAsync(execution.Id);
    Assert.Equal(EExecutionStatus.Failed, reloaded!.Status);
    Assert.Equal(EExecutionFailureKind.Interrupted, reloaded.FailureKind);
    Assert.Null(reloaded.ClaimHeartbeatAt);

    var stillExpired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, MaxSilence);
    Assert.DoesNotContain(stillExpired, e => e.Id == execution.Id);
  }
}
