using PeopleBudget.Orchestrator.TestCommon;
using Mongo2Go;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.IntegrationTests.Execution;

/// <summary>
/// Reivindicacao da fila contra um Mongo real (RIC-119, risco R-01).
///
/// E o unico ponto do desenho onde uma falha silenciosa custa caro: se duas instancias
/// reivindicarem a mesma execucao, as duas conduzem o mesmo workflow e duplicam efeito externo
/// (commit, push, PR, comentario no tracker). Por isso a exclusividade e do banco, numa escrita
/// condicional unica — e por isso este teste existe contra Mongo, nao contra substituto.
/// </summary>
public class ExecutionClaimConcurrencyTests : IAsyncLifetime
{
  private MongoDbRunner _runner = default!;
  private IMongoDatabase _database = default!;
  private MongoWorkflowExecutionRepository _repository = default!;

  public Task InitializeAsync()
  {
    MongoClassMapRegistration.Register();
    _runner = MongoDbRunner.Start();
    _database = new MongoClient(_runner.ConnectionString)
      .GetDatabase($"claim-tests-{Guid.NewGuid():N}");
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
  public async Task TryClaimNext_ComDuasTentativasSimultaneas_SoUmaVence()
  {
    await _repository.AddAsync(Queued());

    var first = _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);
    var second = _repository.TryClaimNextQueuedAsync("worker-2", DateTime.UtcNow);
    var results = await Task.WhenAll(first, second);

    var winners = results.Where(r => r != null).ToList();
    Assert.Single(winners);
    Assert.Contains(winners[0]!.ClaimedBy, new[] { "worker-1", "worker-2" });
    Assert.Equal(EExecutionStatus.Running, winners[0]!.Status);
  }

  /// <summary>
  /// Varias instancias disputando varias execucoes: ninguem pode receber a mesma duas vezes.
  /// </summary>
  [Fact]
  public async Task TryClaimNext_ComVariasExecucoesEVariosWorkers_NuncaRepeteExecucao()
  {
    for (var i = 0; i < 5; i++) await _repository.AddAsync(Queued($"DRH-{i} - T"));

    var attempts = Enumerable.Range(0, 10)
      .Select(i => _repository.TryClaimNextQueuedAsync($"worker-{i}", DateTime.UtcNow));
    var claimed = (await Task.WhenAll(attempts)).Where(r => r != null).ToList();

    Assert.Equal(5, claimed.Count);
    Assert.Equal(5, claimed.Select(c => c!.Id).Distinct().Count());
  }

  [Fact]
  public async Task TryClaimNext_RespeitaOrdemFifoPelaEntradaNaFila()
  {
    var primeira = Queued("DRH-PRIMEIRA - T");
    await _repository.AddAsync(primeira);
    await Task.Delay(20);
    await _repository.AddAsync(Queued("DRH-SEGUNDA - T"));

    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.NotNull(claimed);
    Assert.Equal(primeira.Id, claimed!.Id);
  }

  /// <summary>
  /// Execucao do modelo B e conduzida por uma CLI externa viva. Reivindica-la mataria a
  /// orquestracao de quem esta de fato no comando (risco R-02).
  /// </summary>
  [Fact]
  public async Task TryClaimNext_IgnoraExecucaoDoModeloB()
  {
    await _repository.AddAsync(WorkflowExecution.RegisterTracking(
      new WorkflowId(Guid.NewGuid()), Guid.NewGuid(), "DRH-9 - T", "basic", DateTime.UtcNow));

    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.Null(claimed);
  }

  [Fact]
  public async Task TryClaimNext_SemNadaNaFila_RetornaNulo()
  {
    Assert.Null(await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow));
  }

  [Fact]
  public async Task TouchClaim_DoDonoRenova_DeOutroNaoRenova()
  {
    await _repository.AddAsync(Queued());
    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.True(await _repository.TouchClaimAsync(claimed!.Id, "worker-1", DateTime.UtcNow));
    Assert.False(await _repository.TouchClaimAsync(claimed.Id, "worker-2", DateTime.UtcNow));
  }

  [Fact]
  public async Task ListExpiredClaims_TrazSoQuemParouDeDarSinalDeVida()
  {
    await _repository.AddAsync(Queued("DRH-VIVA - T"));
    var viva = await _repository.TryClaimNextQueuedAsync("worker-vivo", DateTime.UtcNow);

    await _repository.AddAsync(Queued("DRH-MORTA - T"));
    var morta = await _repository.TryClaimNextQueuedAsync("worker-morto", DateTime.UtcNow.AddHours(-2));

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, TimeSpan.FromMinutes(5));

    Assert.Contains(expired, e => e.Id == morta!.Id);
    Assert.DoesNotContain(expired, e => e.Id == viva!.Id);
  }

  /// <summary>
  /// Execucao enfileirada nunca e candidata a readocao: ela nao tem dono e nao foi abandonada,
  /// esta apenas esperando vaga.
  /// </summary>
  [Fact]
  public async Task ListExpiredClaims_IgnoraExecucaoAindaNaFila()
  {
    await _repository.AddAsync(Queued());

    var expired = await _repository.ListExpiredClaimsAsync(DateTime.UtcNow, TimeSpan.FromMinutes(5));

    Assert.Empty(expired);
  }
}
