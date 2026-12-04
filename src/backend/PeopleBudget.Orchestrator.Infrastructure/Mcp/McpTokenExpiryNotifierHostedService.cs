using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp;

/// <summary>
/// Avisa no sino quando o token de um MCP cadastrado em Configuracao pessoal &gt; MCPs esta para
/// vencer (ou venceu), uma notificacao por usuario e servidor, reconciliada a cada ciclo: token
/// renovado ou removido limpa o aviso. Sem validade informada nao ha aviso.
/// Best-effort: falha de um ciclo e logada e o proximo tenta de novo.
/// </summary>
public sealed class McpTokenExpiryNotifierHostedService : BackgroundService
{
  private const string SourcePrefix = "mcp-token-expiring:";
  private const string ActionRoute = "/settings/personal";
  private const int PageSize = 200;

  private static readonly TimeSpan InitialDelay = TimeSpan.FromMinutes(1);
  private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

  private readonly IServiceScopeFactory _scopeFactory;
  private readonly ILogger<McpTokenExpiryNotifierHostedService> _logger;

  public McpTokenExpiryNotifierHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<McpTokenExpiryNotifierHostedService> logger)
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
      await ReconcileAsync(
        scope.ServiceProvider.GetRequiredService<IUserRepository>(),
        scope.ServiceProvider.GetRequiredService<IMcpServerRepository>(),
        scope.ServiceProvider.GetRequiredService<INotificationService>(),
        DateTime.Today,
        ct);
    }
    catch (OperationCanceledException)
    {
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "Aviso de vencimento de token MCP: ciclo falhou; sera tentado no proximo intervalo.");
    }
  }

  /// <summary>Um ciclo: avisa os tokens que vencem em ate 7 dias e limpa os demais.</summary>
  internal static async Task ReconcileAsync(
    IUserRepository users,
    IMcpServerRepository servers,
    INotificationService notifications,
    DateTime today,
    CancellationToken ct)
  {
    var names = (await servers.GetAllAsync(ct)).ToDictionary(s => s.Id.Value, s => s.Name);

    for (var page = 1; ; page++)
    {
      var (items, total) = await users.ListAsync(null, null, true, null, page, PageSize, ct: ct);

      foreach (var user in items)
      foreach (var membership in user.Projects.Where(m => m.IsActive))
      foreach (var reference in membership.McpServers)
      {
        var source = SourcePrefix + reference.McpServerId.Value;
        var status = GetMyMcpCredentialsQueryHandler.StatusOf(reference, fallbackConfigured: false, today);
        var name = names.GetValueOrDefault(reference.McpServerId.Value, "MCP");

        if (status is "expiring" or "expired")
        {
          var expired = status == "expired";
          await notifications.UpsertBySourceAsync(
            user.Id.Value,
            membership.ProjectId.Value,
            source,
            expired ? $"Token do MCP {name} venceu" : $"Token do MCP {name} vence em breve",
            $"O token do MCP '{name}' {(expired ? "venceu" : "vence")} em {reference.ExpiresAt:dd/MM/yyyy}. "
              + "Gere um novo e atualize em Configuracao pessoal > MCPs.",
            expired ? ENotificationCategory.Error : ENotificationCategory.Warning,
            ActionRoute,
            ct);
        }
        else
        {
          await notifications.ClearBySourceAsync(source, user.Id.Value, ct);
        }
      }

      if (items.Count == 0 || page * PageSize >= total)
        break;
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
