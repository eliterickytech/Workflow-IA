using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
namespace PeopleBudget.Orchestrator.Infrastructure.Health;

/// <summary>
/// Reconcilia as notificacoes de saude do sistema (drift de catalogo + saude do
/// indice) periodicamente e logo apos o boot, via <see cref="ISystemHealthNotifier"/>.
/// Best-effort: qualquer falha de um ciclo e logada e nao derruba o servico.
/// </summary>
public sealed class SystemHealthNotifierHostedService : BackgroundService
{
  private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

  private readonly IServiceScopeFactory _scopeFactory;
  private readonly ILogger<SystemHealthNotifierHostedService> _logger;

  public SystemHealthNotifierHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<SystemHealthNotifierHostedService> logger)
  {
    _scopeFactory = scopeFactory;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    try
    {
      await Task.Delay(InitialDelay, stoppingToken);
    }
    catch (OperationCanceledException)
    {
      return;
    }

    using var timer = new PeriodicTimer(Interval);
    do
    {
      await RunCycleAsync(stoppingToken);
    }
    while (await WaitForNextTickAsync(timer, stoppingToken));
  }

  private async Task RunCycleAsync(CancellationToken ct)
  {
    try
    {
      using var scope = _scopeFactory.CreateScope();
      var notifier = scope.ServiceProvider.GetRequiredService<ISystemHealthNotifier>();
      await notifier.RefreshAsync(ct);
    }
    catch (OperationCanceledException)
    {
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "SystemHealthNotifier: ciclo falhou; sera tentado no proximo intervalo.");
    }
  }

  private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken ct)
  {
    try
    {
      return await timer.WaitForNextTickAsync(ct);
    }
    catch (OperationCanceledException)
    {
      return false;
    }
  }
}
