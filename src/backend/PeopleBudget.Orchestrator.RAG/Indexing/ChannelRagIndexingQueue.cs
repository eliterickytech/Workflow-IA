using System.Threading.Channels;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// Fila em memoria (<see cref="Channel{T}"/>) de jobs de indexacao RAG (RIC-148),
/// registrada como singleton. O produtor enfileira via <see cref="IRagIndexingQueue"/>
/// e o <see cref="RagIndexingHostedService"/> consome pelo <see cref="Reader"/>.
/// </summary>
public class ChannelRagIndexingQueue : IRagIndexingQueue
{
  private readonly Channel<RagIndexingJob> _channel;

  public ChannelRagIndexingQueue()
  {
    _channel = Channel.CreateBounded<RagIndexingJob>(new BoundedChannelOptions(256)
    {
      FullMode = BoundedChannelFullMode.Wait,
      SingleReader = true,
      SingleWriter = false
    });
  }

  /// <summary>Leitor consumido pelo hosted service em background.</summary>
  public ChannelReader<RagIndexingJob> Reader => _channel.Reader;

  public ValueTask EnqueueAsync(RagIndexingJob job, CancellationToken ct = default)
    => _channel.Writer.WriteAsync(job, ct);
}
