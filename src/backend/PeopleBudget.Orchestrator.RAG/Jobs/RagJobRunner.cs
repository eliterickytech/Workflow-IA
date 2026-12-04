using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.RAG.Embeddings;

namespace PeopleBudget.Orchestrator.RAG.Jobs;

/// <summary>
/// Executa os trabalhos pesados do RAG fora da requisicao que os pediu.
///
/// <para>Reindexar 947 arquivos leva cerca de 10 minutos; vetorizar 9.144 chunks, cerca de 40.
/// Nenhuma requisicao HTTP espera isso — antes da fila, esses dois caminhos so existiam na CLI,
/// o que obrigava abrir terminal e informar <c>--user</c> a mao.</para>
///
/// <para><b>Restaura o contexto de usuario do trabalho.</b> A chave de embedding e credencial
/// pessoal e o resolvedor a busca pelo usuario corrente; num <see cref="BackgroundService"/> nao
/// existe requisicao, logo nao existe usuario corrente. Sem repor o que veio no trabalho, a
/// indexacao roda sem chave e grava chunk sem vetor — foi assim que 9.144 chunks ficaram sem
/// embedding sem ninguem perceber.</para>
///
/// <para>Escopo proprio por trabalho: os servicos do RAG sao <c>Scoped</c> e um
/// <c>BackgroundService</c> e singleton. Reaproveitar um escopo entre trabalhos manteria
/// conexao e contexto de usuario de um no outro.</para>
///
/// <para>Falha de um trabalho NAO derruba o runner: marca o trabalho como falho, com o motivo
/// legivel, e volta a esperar o proximo. Um erro de rede ao vetorizar nao pode impedir a
/// proxima reindexacao.</para>
/// </summary>
public sealed class RagJobRunner : BackgroundService
{
  private readonly IRagJobQueue _queue;
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly ILogger<RagJobRunner> _logger;

  public RagJobRunner(
    IRagJobQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<RagJobRunner> logger)
  {
    _queue = queue;
    _scopeFactory = scopeFactory;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    _logger.LogInformation("Runner de trabalhos do RAG no ar.");

    while (!stoppingToken.IsCancellationRequested)
    {
      RagJob job;
      try
      {
        job = await _queue.DequeueAsync(stoppingToken);
      }
      catch (OperationCanceledException)
      {
        break;
      }

      await RunAsync(job, stoppingToken);
    }

    _logger.LogInformation("Runner de trabalhos do RAG encerrado.");
  }

  private async Task RunAsync(RagJob job, CancellationToken ct)
  {
    job.Status = ERagJobStatus.Running;
    job.StartedAt = DateTime.UtcNow;
    job.Progress = job.Kind switch
    {
      ERagJobKind.Reindex => "Reindexando a documentacao configurada.",
      ERagJobKind.RepairEmbeddings => "Gerando os embeddings pendentes.",
      ERagJobKind.Evaluate => "Avaliando a recuperacao.",
      ERagJobKind.BackfillMemories => "Destilando memorias de execucao.",
      _ => "Em execucao."
    };

    using var scope = _scopeFactory.CreateScope();

    var accessor = scope.ServiceProvider.GetService<IOpenAIConnectionContextAccessor>();
    if (accessor is not null)
    {
      accessor.UserIdOrEmail = job.UserIdOrEmail;
      accessor.ProjectId = job.ProjectId;
    }

    try
    {
      job.Result = job.Kind switch
      {
        ERagJobKind.Reindex => await ReindexAsync(scope.ServiceProvider, job, ct),
        ERagJobKind.RepairEmbeddings => await RepairAsync(scope.ServiceProvider, ct),
        ERagJobKind.Evaluate => await EvaluateAsync(scope.ServiceProvider, job, ct),
        ERagJobKind.BackfillMemories => await BackfillAsync(scope.ServiceProvider, job, ct),
        _ => throw new InvalidOperationException($"Trabalho '{job.Kind}' sem execucao definida.")
      };

      job.Status = ERagJobStatus.Completed;
      job.Progress = null;
      _logger.LogInformation("Trabalho {Kind} concluido: {Result}", job.Kind, job.Result);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      job.Status = ERagJobStatus.Failed;
      job.Error = "Interrompido: o servico foi encerrado durante a execucao.";
      job.Progress = null;
    }
    catch (Exception ex)
    {
      job.Status = ERagJobStatus.Failed;
      job.Error = ex.Message;
      job.Progress = null;
      _logger.LogError(ex, "Trabalho {Kind} ({JobId}) falhou.", job.Kind, job.Id);
    }
    finally
    {
      job.FinishedAt = DateTime.UtcNow;
    }
  }

  private static async Task<string> ReindexAsync(
    IServiceProvider services, RagJob job, CancellationToken ct)
  {
    var indexer = services.GetRequiredService<IRagDocumentIndexer>();
    var result = await indexer.IndexAsync(
      new DocumentKnowledgeIndexRequest(job.Categories.ToList(), job.Force, job.ProjectId), ct);

    return $"{result.FilesIndexed} arquivo(s), {result.ChunksIndexed} chunk(s), "
           + $"{result.SourcesIndexed} fonte(s).";
  }

  private static async Task<string> RepairAsync(IServiceProvider services, CancellationToken ct)
  {
    var diagnostics = services.GetRequiredService<IRagDiagnostics>();
    var result = await diagnostics.RepairEmbeddingsAsync(ct);

    var repaired = result.Collections.Sum(c => c.Repaired);
    var failed = result.Collections.Sum(c => c.Failed);

    return failed == 0
      ? $"{repaired} embedding(s) gerado(s)."
      : $"{repaired} embedding(s) gerado(s), {failed} falha(s).";
  }

  /// <summary>
  /// Avaliacao da recuperacao sobre o banco de perguntas.
  ///
  /// <para>Demora minutos porque cada pergunta faz busca real, e com reranker por LLM o
  /// resultado VARIA entre execucoes — por isso o resumo traz a comparacao com a rodada
  /// anterior, e nao um numero absoluto.</para>
  /// </summary>
  /// <param name="services">Escopo do trabalho.</param>
  /// <param name="job">Trabalho em execucao, que recebe o progresso linha a linha.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo com acertos e MRR.</returns>
  private static async Task<string> EvaluateAsync(
    IServiceProvider services, RagJob job, CancellationToken ct)
  {
    var evaluator = services.GetRequiredService<IRagEvaluator>();
    var summary = await evaluator.RunAsync(10, linha => job.Progress = linha, ct);

    return $"{summary.Questions} pergunta(s) | Hit@1 {summary.HitAt1} | Hit@3 {summary.HitAt3} "
           + $"| Hit@5 {summary.HitAt5} | MRR {summary.Mrr:0.000} | caminho {summary.SearchPath}";
  }

  /// <summary>
  /// Destilacao retroativa das memorias de execucao, para execucoes concluidas antes de o
  /// destilador existir.
  /// </summary>
  /// <param name="services">Escopo do trabalho.</param>
  /// <param name="job">Trabalho em execucao, que recebe o progresso linha a linha.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Totais do que foi varrido e destilado.</returns>
  private static async Task<string> BackfillAsync(
    IServiceProvider services, RagJob job, CancellationToken ct)
  {
    var backfill = services.GetRequiredService<IRagMemoryBackfill>();
    var result = await backfill.BackfillAsync(linha => job.Progress = linha, ct);

    return $"{result.Scanned} varrida(s), {result.Distilled} destilada(s), "
           + $"{result.AlreadyDistilled} ja existia(m), {result.Failed} falha(s).";
  }
}
