using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Email;

// Cobre o dispatcher em background: entrega uma mensagem enfileirada via IEmailSender
// (resolvido por escopo), aplica retry em falha transiente e desiste apos o maximo de
// tentativas sem derrubar o loop. RetryBaseDelaySeconds=0 mantem o teste rapido.
public class EmailDispatcherHostedServiceTests
{
  // Sender controlavel: falha as N primeiras chamadas e sinaliza quando atinge a
  // chamada alvo. Registrado como singleton para manter o contador entre os escopos
  // que o dispatcher cria por tentativa.
  private sealed class FakeSender : IEmailSender
  {
    private readonly int _failuresBeforeSuccess;
    private readonly int _signalAtCall;
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _calls;

    public FakeSender(int failuresBeforeSuccess, int signalAtCall)
    {
      _failuresBeforeSuccess = failuresBeforeSuccess;
      _signalAtCall = signalAtCall;
    }

    public int Calls => Volatile.Read(ref _calls);
    public Task Reached => _reached.Task;

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
      var n = Interlocked.Increment(ref _calls);
      if (n >= _signalAtCall)
        _reached.TrySetResult();
      if (n <= _failuresBeforeSuccess)
        throw new InvalidOperationException("falha transiente simulada");
      return Task.CompletedTask;
    }
  }

  private static (EmailDispatcherHostedService Service, ChannelEmailQueue Queue) Build(
    FakeSender sender, EmailOptions options)
  {
    var services = new ServiceCollection();
    services.AddSingleton<IEmailSender>(sender);
    var provider = services.BuildServiceProvider();

    var opts = Options.Create(options);
    var queue = new ChannelEmailQueue(opts);
    var service = new EmailDispatcherHostedService(
      queue,
      provider.GetRequiredService<IServiceScopeFactory>(),
      opts,
      Substitute.For<ILogger<EmailDispatcherHostedService>>());

    return (service, queue);
  }

  private static EmailMessage Message()
    => new("dev@totvs.com.br", "Dev", "Assunto", "<p>corpo</p>");

  private static async Task AwaitReachedAsync(FakeSender sender)
  {
    var done = await Task.WhenAny(sender.Reached, Task.Delay(TimeSpan.FromSeconds(5)));
    Assert.True(done == sender.Reached, "o sender nao alcancou o numero de chamadas esperado no tempo limite.");
  }

  [Fact]
  public async Task Delivers_EnqueuedMessage_Once_OnSuccess()
  {
    var sender = new FakeSender(failuresBeforeSuccess: 0, signalAtCall: 1);
    var (service, queue) = Build(sender, new EmailOptions { RetryBaseDelaySeconds = 0, MaxDeliveryRetries = 3 });

    await service.StartAsync(CancellationToken.None);
    await queue.EnqueueAsync(Message());
    await AwaitReachedAsync(sender);
    await service.StopAsync(CancellationToken.None);

    Assert.Equal(1, sender.Calls);
  }

  [Fact]
  public async Task Retries_TransientFailures_ThenSucceeds()
  {
    var sender = new FakeSender(failuresBeforeSuccess: 2, signalAtCall: 3);
    var (service, queue) = Build(sender, new EmailOptions { RetryBaseDelaySeconds = 0, MaxDeliveryRetries = 3 });

    await service.StartAsync(CancellationToken.None);
    await queue.EnqueueAsync(Message());
    await AwaitReachedAsync(sender);
    await service.StopAsync(CancellationToken.None);

    Assert.Equal(3, sender.Calls); // 2 falhas + 1 sucesso
  }

  [Fact]
  public async Task GivesUp_AfterMaxRetries_WithoutCrashingLoop()
  {
    // Sempre falha; MaxDeliveryRetries=2 => 3 tentativas totais, depois descarta.
    var sender = new FakeSender(failuresBeforeSuccess: int.MaxValue, signalAtCall: 3);
    var (service, queue) = Build(sender, new EmailOptions { RetryBaseDelaySeconds = 0, MaxDeliveryRetries = 2 });

    await service.StartAsync(CancellationToken.None);
    await queue.EnqueueAsync(Message());
    await AwaitReachedAsync(sender);
    await service.StopAsync(CancellationToken.None);

    Assert.Equal(3, sender.Calls); // 1 + 2 retries, sem loop infinito
  }
}
