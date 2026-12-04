using System.Collections.Concurrent;
using System.Threading.Channels;

namespace PeopleBudget.Orchestrator.RAG.Jobs;

/// <summary>Fila dos trabalhos pesados do RAG e consulta do andamento.</summary>
public interface IRagJobQueue
{
  /// <summary>
  /// Enfileira um trabalho, ou devolve o que JA esta em andamento do mesmo tipo.
  /// </summary>
  /// <param name="job">O trabalho a enfileirar.</param>
  /// <returns>O trabalho enfileirado, ou o equivalente ja em curso.</returns>
  RagJob Enqueue(RagJob job);

  /// <summary>Andamento de um trabalho, ou null quando o id nao existe mais.</summary>
  RagJob? Get(Guid id);

  /// <summary>Trabalhos conhecidos, do mais recente para o mais antigo.</summary>
  IReadOnlyList<RagJob> List();

  /// <summary>Aguarda o proximo trabalho da fila. Usado pelo runner.</summary>
  ValueTask<RagJob> DequeueAsync(CancellationToken ct);
}

/// <summary>
/// Fila em memoria, um trabalho por vez.
///
/// <para><b>Um por vez de proposito.</b> Reindexar e vetorizar disputam o mesmo Mongo e a mesma
/// cota de embedding; rodar dois em paralelo nao termina antes, so deixa os dois lentos e
/// atrapalha quem esta usando a busca.</para>
///
/// <para><b>Disparo duplicado nao enfileira de novo.</b> Dois cliques no botao da tela, ou dois
/// operadores ao mesmo tempo, recebem o MESMO trabalho em andamento. Sem isso, a fila acumularia
/// reindexacoes identicas que apenas repetiriam o trabalho ja em curso.</para>
///
/// <para><b>Limitacao declarada:</b> fila e historico vivem em memoria e somem se o processo
/// reiniciar. Para operacao de manutencao disparada da tela isso e aceitavel — o trabalho e
/// idempotente e pode ser disparado de novo. Persistir exigiria colecao propria, o que so se
/// justifica se houver agendamento ou auditoria de quem reindexou.</para>
/// </summary>
public sealed class RagJobQueue : IRagJobQueue
{
  private const int HistoryLimit = 20;

  private readonly Channel<RagJob> _channel = Channel.CreateUnbounded<RagJob>();
  private readonly ConcurrentDictionary<Guid, RagJob> _jobs = new();

  public RagJob Enqueue(RagJob job)
  {
    var running = _jobs.Values.FirstOrDefault(existing =>
      existing.Kind == job.Kind
      && existing.ProjectId == job.ProjectId
      && existing.UserIdOrEmail == job.UserIdOrEmail
      && existing.Force == job.Force
      && existing.Categories.OrderBy(c => c).SequenceEqual(job.Categories.OrderBy(c => c))
      && existing.Status is ERagJobStatus.Queued or ERagJobStatus.Running);

    if (running is not null)
      return running;

    _jobs[job.Id] = job;
    TrimHistory();
    _channel.Writer.TryWrite(job);
    return job;
  }

  public RagJob? Get(Guid id) => _jobs.TryGetValue(id, out var job) ? job : null;

  public IReadOnlyList<RagJob> List()
    => _jobs.Values.OrderByDescending(j => j.QueuedAt).ToList();

  public ValueTask<RagJob> DequeueAsync(CancellationToken ct)
    => _channel.Reader.ReadAsync(ct);

  /// <summary>Mantem o historico curto: interessa o que esta em curso e os ultimos resultados,
  /// nao o registro de todas as reindexacoes desde que o processo subiu.</summary>
  private void TrimHistory()
  {
    if (_jobs.Count <= HistoryLimit)
      return;

    var descartaveis = _jobs.Values
      .Where(j => j.Status is ERagJobStatus.Completed or ERagJobStatus.Failed)
      .OrderBy(j => j.QueuedAt)
      .Take(_jobs.Count - HistoryLimit)
      .ToList();

    foreach (var job in descartaveis)
      _jobs.TryRemove(job.Id, out _);
  }
}
