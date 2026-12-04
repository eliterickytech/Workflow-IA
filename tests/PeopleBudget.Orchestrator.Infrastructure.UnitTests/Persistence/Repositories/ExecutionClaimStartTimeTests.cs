using PeopleBudget.Orchestrator.TestCommon;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

/// <summary>
/// O inicio da execucao reivindicada pelo worker (RIC-253).
///
/// <para>A regra: <b>tempo de fila nao e tempo de trabalho</b>. <c>Enqueue</c> grava
/// <c>StartedAt</c> junto com <c>QueuedAt</c> porque ainda nao ha o que medir; quem corrige e a
/// primeira posse. Ao RETOMAR depois de um gate, o inicio original tem de sobreviver — senao a
/// duracao exibida vira so a do ultimo trecho.</para>
///
/// <para>Essa regra vive em <see cref="WorkflowExecution.TryClaim"/> e existia sem nunca rodar:
/// o claim mudava o status por filtro, sem materializar o aggregate. O efeito era medir fila
/// como trabalho — em dados reais, 8 de 11 execucoes, uma delas exibindo 3h01 onde foram 1h26 e
/// outra 5min36 onde foram 43 segundos. Estes testes existem para que o metodo nao volte a ser
/// decorativo.</para>
/// </summary>
[Collection("mongo")]
public class ExecutionClaimStartTimeTests
{
  private readonly MongoWorkflowExecutionRepository _repository;

  public ExecutionClaimStartTimeTests(MongoFixture fixture)
  {
    fixture.Reset<WorkflowExecution>("executions");
    _repository = new MongoWorkflowExecutionRepository(fixture.Database, new NoOpDomainEventDispatcher());
  }

  /// <summary>Cria uma execucao na fila, pronta para o worker.</summary>
  /// <param name="activity">Nome da atividade.</param>
  /// <returns>Execucao com status Pending e sem dono.</returns>
  private static WorkflowExecution Queued(string activity = "DRH-1 - Titulo")
    => WorkflowExecution.Enqueue(
      new WorkflowId(Guid.NewGuid()), "S", activity, "contexto", new List<string>());

  /// <summary>
  /// Primeira posse: o inicio passa a contar da reivindicacao, nao do enfileiramento. E o teste
  /// que falha se a regra voltar a ficar so no aggregate sem ninguem chamar.
  /// </summary>
  [Fact]
  public async Task PrimeiraPosse_InicioContaDaReivindicacao_NaoDaFila()
  {
    var execution = Queued();
    var enfileiradoEm = execution.StartedAt;
    await _repository.AddAsync(execution);

    var reivindicadoEm = enfileiradoEm.AddMinutes(95);
    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", reivindicadoEm);

    Assert.NotNull(claimed);
    Assert.Equal(reivindicadoEm.ToUniversalTime(), claimed!.StartedAt, TimeSpan.FromSeconds(1));
    Assert.True(
      claimed.StartedAt > enfileiradoEm,
      "o inicio precisa avancar para o instante da posse, senao a fila entra na duracao");
  }

  /// <summary>
  /// O inicio corrigido tem de estar NO BANCO, nao so no objeto devolvido: quem le a execucao
  /// depois — o Portal, o painel — vai buscar o documento, nao a instancia desta chamada.
  /// </summary>
  [Fact]
  public async Task PrimeiraPosse_InicioCorrigido_Persiste()
  {
    var execution = Queued();
    var enfileiradoEm = execution.StartedAt;
    await _repository.AddAsync(execution);

    var reivindicadoEm = enfileiradoEm.AddMinutes(30);
    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", reivindicadoEm);
    var relido = await _repository.GetByIdAsync(claimed!.Id);

    Assert.NotNull(relido);
    Assert.Equal(reivindicadoEm.ToUniversalTime(), relido!.StartedAt, TimeSpan.FromSeconds(1));
  }

  /// <summary>
  /// Retomada depois de gate: o inicio ORIGINAL sobrevive. A execucao volta para a fila a cada
  /// gate aprovado, e reescrever o inicio a cada retomada faria a duracao mostrar so o ultimo
  /// trecho — uma execucao de 4 horas aparecendo como 17 minutos.
  /// </summary>
  [Fact]
  public async Task Retomada_PreservaOInicioOriginal()
  {
    var execution = Queued();
    await _repository.AddAsync(execution);

    var primeiraPosse = execution.StartedAt.AddMinutes(10);
    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", primeiraPosse);
    Assert.NotNull(claimed);

    claimed!.StartStepRun(Guid.NewGuid(), "agente", 1, DateTime.UtcNow);
    claimed.RequeueForWorker();
    await _repository.UpdateAsync(claimed);

    var inicioAntesDaRetomada = claimed.StartedAt;
    var retomadaEm = inicioAntesDaRetomada.AddHours(4);
    var reclaimed = await _repository.TryClaimNextQueuedAsync("worker-1", retomadaEm);

    Assert.NotNull(reclaimed);
    Assert.Equal(inicioAntesDaRetomada, reclaimed!.StartedAt, TimeSpan.FromSeconds(1));
  }

  /// <summary>
  /// A posse carrega o evento de inicio. Sem materializar o aggregate no claim, nenhum
  /// assinante enxergava o comeco de uma execucao conduzida por worker.
  /// </summary>
  [Fact]
  public async Task Posse_AcumulaOEventoDeInicio()
  {
    await _repository.AddAsync(Queued());

    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.NotNull(claimed);
    Assert.Contains(claimed!.DomainEvents, evento => evento is WorkflowStartedEvent);
  }

  /// <summary>
  /// A posse continua gravada: status, dono e sinal de vida. O conserto do inicio nao pode ter
  /// custado a propria reivindicacao.
  /// </summary>
  [Fact]
  public async Task Posse_GravaStatusDonoESinalDeVida()
  {
    await _repository.AddAsync(Queued());

    var agora = DateTime.UtcNow;
    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", agora);
    var relido = await _repository.GetByIdAsync(claimed!.Id);

    Assert.Equal(EExecutionStatus.Running, relido!.Status);
    Assert.Equal("worker-1", relido.ClaimedBy);
    Assert.Equal(agora.ToUniversalTime(), relido.ClaimedAt!.Value, TimeSpan.FromSeconds(1));
    Assert.Equal(agora.ToUniversalTime(), relido.ClaimHeartbeatAt!.Value, TimeSpan.FromSeconds(1));
  }

  /// <summary>Fila vazia devolve null e nao inventa execucao.</summary>
  [Fact]
  public async Task FilaVazia_DevolveNull()
  {
    Assert.Null(await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow));
  }

  /// <summary>
  /// A ordem da fila e por chegada: quem esperou mais e servido primeiro. O
  /// <c>ReturnDocument.Before</c> mudou o que a operacao devolve, nao qual documento ela escolhe.
  /// </summary>
  [Fact]
  public async Task Fila_ServeAMaisAntigaPrimeiro()
  {
    var antiga = Queued("DRH-1 - Antiga");
    await _repository.AddAsync(antiga);
    await Task.Delay(30);
    await _repository.AddAsync(Queued("DRH-2 - Nova"));

    var claimed = await _repository.TryClaimNextQueuedAsync("worker-1", DateTime.UtcNow);

    Assert.Equal(antiga.Id, claimed!.Id);
  }
}
