using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Email;

// Cobre a fila em memoria: uma mensagem enfileirada e lida pelo Reader (que o
// dispatcher consome) e a ordem FIFO e preservada.
public class ChannelEmailQueueTests
{
  private static ChannelEmailQueue Build(int capacity = 10)
    => new(Options.Create(new EmailOptions { QueueCapacity = capacity }));

  [Fact]
  public async Task Enqueue_thenReader_YieldsSameMessage()
  {
    var queue = Build();
    var message = new EmailMessage("dev@totvs.com.br", "Dev", "Assunto", "<p>corpo</p>");

    await queue.EnqueueAsync(message);
    var read = await queue.Reader.ReadAsync();

    Assert.Same(message, read);
  }

  [Fact]
  public async Task Enqueue_PreservesFifoOrder()
  {
    var queue = Build();
    var first = new EmailMessage("a@totvs.com.br", null, "1", "<p>1</p>");
    var second = new EmailMessage("b@totvs.com.br", null, "2", "<p>2</p>");

    await queue.EnqueueAsync(first);
    await queue.EnqueueAsync(second);

    Assert.Same(first, await queue.Reader.ReadAsync());
    Assert.Same(second, await queue.Reader.ReadAsync());
  }
}
