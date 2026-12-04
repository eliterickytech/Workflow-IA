using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Email;
using PeopleBudget.Orchestrator.Application.Models.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;
namespace PeopleBudget.Orchestrator.Infrastructure.Email;

/// <summary>Consumidor em background da <see cref="ChannelEmailQueue"/>. Para cada
/// mensagem cria um escopo, resolve o <see cref="IEmailSender"/> do provedor
/// configurado e entrega com retry + backoff exponencial. Uma falha definitiva e
/// logada e a mensagem descartada — o loop segue vivo para as proximas.</summary>
public class EmailDispatcherHostedService : BackgroundService
{
  private readonly ChannelEmailQueue _queue;
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly EmailOptions _options;
  private readonly ILogger<EmailDispatcherHostedService> _logger;

  public EmailDispatcherHostedService(
    ChannelEmailQueue queue,
    IServiceScopeFactory scopeFactory,
    IOptions<EmailOptions> options,
    ILogger<EmailDispatcherHostedService> logger)
  {
    _queue = queue;
    _scopeFactory = scopeFactory;
    _options = options.Value;
    _logger = logger;
  }

  /// <summary>Drena a fila enquanto o host estiver vivo. Cada mensagem e entregue
  /// isoladamente; erros nao propagam para nao matar o dispatcher.</summary>
  /// <param name="stoppingToken">Token de shutdown do host.</param>
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    _logger.LogInformation(
      "Email dispatcher iniciado. MaxDeliveryRetries={MaxRetries} RetryBaseDelaySeconds={BaseDelay}.",
      _options.MaxDeliveryRetries,
      _options.RetryBaseDelaySeconds);

    try
    {
      await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
      {
        try
        {
          await DeliverWithRetryAsync(message, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
          return;
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Falha inesperada ao processar e-mail para {To}.", message.ToEmail);
        }
      }
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
    }
  }

  /// <summary>Tenta entregar uma mensagem ate esgotar as retentativas. Backoff
  /// exponencial entre tentativas; ao esgotar, loga erro com contexto e retorna
  /// (a mensagem e descartada, mas o dispatcher continua).</summary>
  /// <param name="message">Mensagem ja renderizada a entregar.</param>
  /// <param name="ct">Token de cancelamento do host.</param>
  private async Task DeliverWithRetryAsync(EmailMessage message, CancellationToken ct)
  {
    var maxRetries = Math.Max(0, _options.MaxDeliveryRetries);

    for (var attempt = 0; ; attempt++)
    {
      try
      {
        using var scope = _scopeFactory.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        await sender.SendAsync(message, ct);

        if (attempt > 0)
          _logger.LogInformation(
            "E-mail para {To} entregue na tentativa {Attempt}.", message.ToEmail, attempt + 1);
        return;
      }
      catch (OperationCanceledException) when (ct.IsCancellationRequested)
      {
        throw;
      }
      catch (Exception ex)
      {
        if (attempt >= maxRetries)
        {
          _logger.LogError(
            ex,
            "E-mail para {To} (assunto: {Subject}) descartado apos {Attempts} tentativa(s).",
            message.ToEmail,
            message.Subject,
            attempt + 1);
          return;
        }

        var delay = TimeSpan.FromSeconds(_options.RetryBaseDelaySeconds * Math.Pow(2, attempt));
        _logger.LogWarning(
          ex,
          "Falha ao enviar e-mail para {To} (tentativa {Attempt}). Nova tentativa em {DelaySeconds}s.",
          message.ToEmail,
          attempt + 1,
          delay.TotalSeconds);
        await Task.Delay(delay, ct);
      }
    }
  }
}
