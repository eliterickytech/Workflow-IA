using System.Threading.Channels;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Email;

/// <summary>Fila de saida em memoria (<see cref="Channel{T}"/>) para e-mails. Registrada
/// como singleton: o produtor enfileira via <see cref="IEmailQueue"/> e o
/// <see cref="EmailDispatcherHostedService"/> consome pelo <see cref="Reader"/>. Limite
/// definido por <see cref="EmailOptions.QueueCapacity"/>; ao encher o produtor aguarda
/// (nao ha descarte silencioso).</summary>
public class ChannelEmailQueue : IEmailQueue
{
  private readonly Channel<EmailMessage> _channel;

  public ChannelEmailQueue(IOptions<EmailOptions> options)
  {
    var capacity = Math.Max(1, options.Value.QueueCapacity);
    _channel = Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(capacity)
    {
      FullMode = BoundedChannelFullMode.Wait,
      SingleReader = true,
      SingleWriter = false,
    });
  }

  /// <summary>Leitor consumido pelo dispatcher em background.</summary>
  public ChannelReader<EmailMessage> Reader => _channel.Reader;

  public ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct = default)
    => _channel.Writer.WriteAsync(message, ct);
}
