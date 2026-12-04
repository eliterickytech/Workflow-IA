using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Worker.Configuration;

namespace PeopleBudget.Orchestrator.Worker;

/// <summary>
/// Conduz as execucoes enfileiradas (RIC-119). Roda em processo SEPARADO da API para que
/// reiniciar a API nao mate execucao em andamento — pela regra de readocao, interrupcao vira
/// falha, entao hospedar isto na API faria todo deploy custar as execucoes em voo.
///
/// Descobre trabalho por varredura curta: fora do processo da API, nao ha como o disparo
/// acordar o worker em memoria.
/// </summary>
public sealed class ExecutionWorker : BackgroundService
{
  private readonly IServiceScopeFactory _scopes;
  private readonly ExecutionWorkerOptions _options;
  private readonly ILogger<ExecutionWorker> _logger;

  /// <summary>
  /// Identifica esta instancia como dona das execucoes que reivindicar. Inclui host e process id
  /// para que, olhando o documento, de para saber QUEM estava conduzindo.
  /// </summary>
  private readonly string _owner =
    $"{Environment.MachineName}/{Environment.ProcessId}/{Guid.NewGuid():N}";

  private readonly SemaphoreSlim _slots;

  public ExecutionWorker(
    IServiceScopeFactory scopes,
    IOptions<ExecutionWorkerOptions> options,
    ILogger<ExecutionWorker> logger)
  {
    _scopes = scopes;
    _options = options.Value;
    _logger = logger;
    _slots = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrent));
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_options.Enabled)
    {
      _logger.LogWarning("Worker de execucao DESLIGADO por configuracao; a fila nao sera consumida.");
      return;
    }

    _logger.LogInformation(
      "Worker de execucao no ar. owner={Owner} concorrencia={Max} varredura={Poll}s",
      _owner, _options.MaxConcurrent, _options.PollIntervalSeconds);

    if (_options.ReadoptOrphansOnStartup)
      await ReadoptOrphansAsync(stoppingToken);

    if (_options.ValidateModelsOnStartup)
      StartModelValidationWarmUp(stoppingToken);

    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds)));

    try
    {
      do
      {
        await DrainQueueAsync(stoppingToken);
      }
      while (await timer.WaitForNextTickAsync(stoppingToken));
    }
    catch (OperationCanceledException)
    {
      _logger.LogInformation("Worker de execucao encerrando junto com o processo.");
    }
  }

  /// <summary>
  /// Reivindica enquanto houver vaga e execucao disponivel. Cada execucao roda em sua propria
  /// tarefa: uma nao pode segurar a fila nem derrubar as demais.
  /// </summary>
  private async Task DrainQueueAsync(CancellationToken ct)
  {
    while (!ct.IsCancellationRequested && await _slots.WaitAsync(TimeSpan.Zero, ct))
    {
      WorkflowExecution? claimed;
      try
      {
        claimed = await ClaimNextAsync(ct);
      }
      catch (Exception ex)
      {
        _slots.Release();
        _logger.LogError(ex, "Falha ao reivindicar execucao; nova tentativa na proxima varredura.");
        return;
      }

      if (claimed == null)
      {
        _slots.Release();
        return;
      }

      _ = RunAsync(claimed, ct);
    }
  }

  private async Task<WorkflowExecution?> ClaimNextAsync(CancellationToken ct)
  {
    using var scope = _scopes.CreateScope();
    var executions = scope.ServiceProvider.GetRequiredService<IWorkflowExecutionRepository>();
    return await executions.TryClaimNextQueuedAsync(_owner, DateTime.UtcNow, ct, Environment.MachineName);
  }

  /// <summary>
  /// Declara de quem e a execucao para o resto da cadeia (RIC-136): o spawn da CLI injeta esse
  /// Guid no ambiente do processo filho, e o <c>ma-hooks</c> age com a sessao desse usuario em
  /// vez de adivinhar. Sem dono registrado a execucao falha; nenhum contexto pessoal
  /// de outro usuario pode ser escolhido por fallback.
  /// </summary>
  private static IDisposable BeginSessionUserScope(WorkflowExecution execution)
    => Guid.TryParse(execution.OwnerUserId, out var ownerUserId)
      ? CliSessionUserScope.Begin(ownerUserId, execution.ProjectId)
      : throw new InvalidOperationException("Execucao sem usuario dono; nao usar configuracoes de outro contexto.");

  private sealed class NullScope : IDisposable
  {
    public static readonly NullScope Instance = new();

    public void Dispose()
    {
    }
  }

  /// <summary>
  /// Conduz a execucao ate estado terminal, mantendo o sinal de vida. A falha e contida aqui:
  /// derrubar o laco por causa de uma execucao pararia a fila inteira.
  /// </summary>
  private async Task RunAsync(WorkflowExecution execution, CancellationToken ct)
  {
    using var target = new CliExecutionTargetScope(execution.Driver == EExecutionDriver.LocalWorker ? "Local" : "Remote");
    using var heartbeat = new CancellationTokenSource();
    using var cancelledByOperator = new CancellationTokenSource();
    using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, cancelledByOperator.Token);

    var beating = KeepAliveAsync(execution.Id, heartbeat.Token, cancelledByOperator);

    try
    {
      _logger.LogInformation("Execucao {Id} reivindicada por {Owner}.", execution.Id, _owner);

      using var sessionUser = BeginSessionUserScope(execution);
      using var scope = _scopes.CreateScope();
      var executor = scope.ServiceProvider.GetRequiredService<IWorkflowExecutor>();
      await executor.RunClaimedAsync(execution, linked.Token);

      _logger.LogInformation(
        "Execucao {Id} encerrada com status {Status}.", execution.Id, execution.Status);
    }
    catch (OperationCanceledException) when (cancelledByOperator.IsCancellationRequested)
    {
      _logger.LogInformation(
        "Execucao {Id} interrompida por cancelamento pedido no Portal.", execution.Id);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Execucao {Id} falhou no worker.", execution.Id);
      await FailStrandedAsync(execution.Id, ex, ct);
    }
    finally
    {
      heartbeat.Cancel();
      try { await beating; } catch (OperationCanceledException) { }
      _slots.Release();
    }
  }

  /// <summary>
  /// Ultima linha de defesa: se a conducao escapou sem encerrar a execucao, ela ficaria em
  /// andamento com posse e sem motivo — pendurada ate a proxima readocao. Encerrar aqui garante
  /// que nenhum caminho de erro deixe execucao viva sem dono.
  /// </summary>
  private async Task FailStrandedAsync(Guid executionId, Exception cause, CancellationToken ct)
  {
    try
    {
      using var scope = _scopes.CreateScope();
      var executions = scope.ServiceProvider.GetRequiredService<IWorkflowExecutionRepository>();

      var current = await executions.GetByIdAsync(executionId, ct);
      if (current == null || current.CompletedAt.HasValue) return;

      current.Fail($"Falha nao tratada no worker: {cause.Message}");
      await executions.UpdateAsync(current, ct);

      _logger.LogWarning("Execucao {Id} encerrada pelo worker apos falha nao tratada.", executionId);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex,
        "Nao foi possivel encerrar a execucao {Id} apos falha; a readocao a pegara no proximo boot.",
        executionId);
    }
  }

  /// <summary>
  /// Renova a posse enquanto a execucao roda e VIGIA o pedido de cancelamento. Sem a renovacao,
  /// execucao longa venceria o prazo e seria readotada em voo — encerrada como interrompida
  /// enquanto ainda trabalhava. O cancelamento do token e o fim normal: significa que a execucao
  /// terminou.
  ///
  /// <para>A vigilancia e o outro lado do cancelamento cooperativo (RIC-227, Frente 6): quem
  /// cancela apenas marca a decisao no banco; quem executa precisa perceber e parar. Sem isso,
  /// cancelar nao tinha efeito nenhum — o worker seguia ate o fim e ainda sobrescrevia o status
  /// ao encerrar, transformando "Cancelada" em "Falhou" segundos depois.</para>
  /// </summary>
  /// <param name="cancelledByOperator">Disparado quando a execucao aparece cancelada no banco.</param>
  private async Task KeepAliveAsync(
    Guid executionId,
    CancellationToken ct,
    CancellationTokenSource cancelledByOperator)
  {
    var interval = TimeSpan.FromSeconds(Math.Max(1, _options.HeartbeatSeconds));
    using var timer = new PeriodicTimer(interval);

    try
    {
      while (await timer.WaitForNextTickAsync(ct))
      {
        using var scope = _scopes.CreateScope();
        var executions = scope.ServiceProvider.GetRequiredService<IWorkflowExecutionRepository>();

        if (await executions.IsCancellationRequestedAsync(executionId, ct))
        {
          _logger.LogInformation(
            "Execucao {Id}: cancelada ou ausente do banco. Interrompendo o passo em andamento — "
            + "seguir trabalhando gastaria token para um registro que ninguem acompanha.",
            executionId);
          await cancelledByOperator.CancelAsync();
          return;
        }

        await executions.TouchClaimAsync(executionId, _owner, DateTime.UtcNow, ct);
      }
    }
    catch (OperationCanceledException)
    {
      _logger.LogDebug("Heartbeat da execucao {Id} encerrado com a execucao.", executionId);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Heartbeat da execucao {Id} falhou.", executionId);
    }
  }

  /// <summary>
  /// Dispara o aquecimento do cache de validade de modelo SEM esperar por ele.
  ///
  /// <para>A sondagem executa a CLI de verdade e leva dezenas de segundos por par; aguardar
  /// aqui atrasaria a primeira varredura da fila na mesma medida — uma sonda que trava a
  /// inicializacao do worker sai mais cara que o defeito que ela previne. Enquanto o cache
  /// nao estiver quente, o preflight simplesmente nao encontra veredito e deixa passar,
  /// exatamente como antes desta barreira existir.</para>
  /// </summary>
  private void StartModelValidationWarmUp(CancellationToken ct)
    => _ = Task.Run(() => WarmUpModelValidationAsync(ct), ct);

  /// <summary>
  /// Pergunta as CLIs, uma vez por processo, quais modelos do catalogo elas aceitam. A falha
  /// e contida: sem cache quente o preflight volta a nao opinar sobre modelo, o que e o
  /// comportamento anterior — nunca motivo para derrubar o worker.
  /// </summary>
  private async Task WarmUpModelValidationAsync(CancellationToken ct)
  {
    try
    {
      using var scope = _scopes.CreateScope();
      var warmUp = scope.ServiceProvider.GetRequiredService<ICliModelCatalogWarmUp>();

      var probed = await warmUp.WarmUpAsync(ct);

      _logger.LogInformation(
        "Validacao de modelo aquecida: {Count} par(es) (CLI, modelo) sondado(s). Mudanca de "
        + "catalogo so sera repercutida no proximo start do worker.", probed);
    }
    catch (OperationCanceledException)
    {
      _logger.LogDebug("Aquecimento da validacao de modelo encerrado junto com o processo.");
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex,
        "Falha ao aquecer a validacao de modelo; o preflight seguira sem opinar sobre modelo.");
    }
  }

  /// <summary>
  /// Encerra execucoes cujo dono morreu. NAO retoma: as etapas aplicam efeito externo (commit,
  /// push, PR, comentario no tracker) e nao ha como saber se a etapa morreu antes ou depois de
  /// aplica-lo — repetir custaria mais caro que pedir uma reexecucao.
  /// </summary>
  private async Task ReadoptOrphansAsync(CancellationToken ct)
  {
    try
    {
      using var scope = _scopes.CreateScope();
      var executions = scope.ServiceProvider.GetRequiredService<IWorkflowExecutionRepository>();

      var timeout = TimeSpan.FromSeconds(Math.Max(1, _options.ClaimTimeoutSeconds));
      var orphans = await executions.ListExpiredClaimsAsync(DateTime.UtcNow, timeout, ct);

      foreach (var orphan in orphans)
      {
        orphan.FailByInterruption(
          "Execucao interrompida: o worker que a conduzia parou de responder. " +
          "Ela NAO foi retomada automaticamente porque etapas ja aplicadas podem ter efeito " +
          "externo (commit, push, PR, comentario no tracker). Reexecute quando quiser.",
          DateTime.UtcNow);

        await executions.UpdateAsync(orphan, ct);
        _logger.LogWarning("Execucao {Id} readotada e encerrada como interrompida.", orphan.Id);
      }

      _logger.LogInformation("Readocao concluida: {Count} execucao(oes) encerrada(s).", orphans.Count);
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Falha na readocao de execucoes orfas; o laco segue normalmente.");
    }
  }
}
