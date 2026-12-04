using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Concilia as notificacoes de saude do sistema (RIC: centralizacao no sino).
/// Recomputa os sinais globais e mantem, por usuario ativo, no maximo uma
/// notificacao ativa por origem. Cada leitura de sinal e best-effort: uma falha
/// numa origem nao impede a outra.
/// </summary>
public sealed class SystemHealthNotifier : ISystemHealthNotifier
{
  /// <summary>Cobertura abaixo deste percentual conta como "fonte com atencao"
  /// (mesma regra da tela Saude do Indice).</summary>
  private const double LowCoverageThreshold = 50d;
  private const int TargetPageSize = 500;

  public const string CatalogDriftSource = "catalog-drift";
  public const string IndexHealthSource = "index-health";

  private readonly ICatalogSyncService _catalog;
  private readonly IRagIndexReader _knowledge;
  private readonly IUserRepository _users;
  private readonly INotificationRepository _notifications;
  private readonly INotificationNotifier _notifier;
  private readonly ILogger<SystemHealthNotifier> _logger;

  public SystemHealthNotifier(
    ICatalogSyncService catalog,
    IRagIndexReader knowledge,
    IUserRepository users,
    INotificationRepository notifications,
    INotificationNotifier notifier,
    ILogger<SystemHealthNotifier> logger)
  {
    _catalog = catalog;
    _knowledge = knowledge;
    _users = users;
    _notifications = notifications;
    _notifier = notifier;
    _logger = logger;
  }

  public async Task RefreshAsync(CancellationToken ct = default)
  {
    var targets = await ResolveTargetsAsync(ct);
    if (targets.Count == 0) return;

    await ReconcileCatalogDriftAsync(targets, ct);
    await ReconcileIndexHealthAsync(targets, ct);
  }

  /// <summary>Destinatarios: todos os usuarios ativos, endereçados pelo seu vinculo
  /// primario (o produto trabalha com um projeto por vez). Sinais de catalogo/indice
  /// sao do PRODUTO, entao todos recebem.</summary>
  private async Task<IReadOnlyList<(Guid UserId, Guid ProjectId)>> ResolveTargetsAsync(CancellationToken ct)
  {
    var (users, total) = await _users.ListAsync(null, null, isActive: true, null, 1, TargetPageSize, ct: ct);
    if (total > TargetPageSize)
      _logger.LogWarning("SystemHealth: {Total} usuarios ativos; notificando so os primeiros {Page}.", total, TargetPageSize);

    var targets = new List<(Guid, Guid)>();
    foreach (var u in users)
    {
      var membership = u.Projects.FirstOrDefault();
      if (membership is null) continue;
      targets.Add((u.Id.Value, membership.ProjectId.Value));
    }
    return targets;
  }

  private async Task ReconcileCatalogDriftAsync(
    IReadOnlyList<(Guid UserId, Guid ProjectId)> targets, CancellationToken ct)
  {
    int drift;
    try
    {
      var status = await _catalog.GetStatusAsync(CatalogSyncScope.System, ct);
      drift = status.Families.Sum(f => f.DriftCount);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "SystemHealth: falha ao ler o status de catalogo; origem ignorada neste ciclo.");
      return;
    }

    if (drift > 0)
      await UpsertAsync(
        targets, CatalogDriftSource,
        "Catalogos fora de sincronia",
        $"{drift} item(ns) do catalogo divergem dos arquivos .ai/. Rode a sincronizacao em Configuracoes > Sincronizacao de catalogos.",
        ENotificationCategory.Warning, ct);
    else
      await ClearAsync(CatalogDriftSource, ct);
  }

  private async Task ReconcileIndexHealthAsync(
    IReadOnlyList<(Guid UserId, Guid ProjectId)> targets, CancellationToken ct)
  {
    int attention;
    try
    {
      var health = await _knowledge.GetHealthAsync(ct);
      attention = health.SourceCoverage
        .Where(s => s.Pct < LowCoverageThreshold)
        .Select(s => s.Name)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Count();
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "SystemHealth: falha ao ler a saude do indice; origem ignorada neste ciclo.");
      return;
    }

    if (attention > 0)
      await UpsertAsync(
        targets, IndexHealthSource,
        "Indice de conhecimento precisa de atencao",
        $"{attention} fonte(s) do indice (RAG) com baixa cobertura ou desatualizadas. Veja em Conhecimento > Saude do Indice.",
        ENotificationCategory.Warning, ct);
    else
      await ClearAsync(IndexHealthSource, ct);
  }

  /// <summary>Garante uma notificacao ativa por (usuario, origem): cria se nao
  /// existir, atualiza a mensagem se a contagem mudou.</summary>
  private async Task UpsertAsync(
    IReadOnlyList<(Guid UserId, Guid ProjectId)> targets,
    string sourceKey, string title, string content, ENotificationCategory category, CancellationToken ct)
  {
    foreach (var (userId, projectId) in targets)
    {
      var existing = await _notifications.GetActiveBySourceAsync(userId, sourceKey, ct);
      if (existing is null)
      {
        var created = NotificationAggregate.Create(projectId, userId, title, content, category, sourceKey);
        await _notifications.AddAsync(created, ct);
        await PushBestEffortAsync(userId, created, ct);
      }
      else if (existing.Title != title || existing.Content != content)
      {
        existing.Refresh(title, content, category);
        await _notifications.UpdateAsync(existing, ct);
        await PushBestEffortAsync(userId, existing, ct);
      }
    }
  }

  /// <summary>Desativa todas as notificacoes ativas de uma origem (condicao resolvida).</summary>
  private async Task ClearAsync(string sourceKey, CancellationToken ct)
  {
    var active = await _notifications.ListActiveBySourceAsync(sourceKey, ct);
    foreach (var notification in active)
    {
      notification.Deactivate();
      await _notifications.UpdateAsync(notification, ct);
    }
  }

  private async Task PushBestEffortAsync(Guid userId, NotificationAggregate notification, CancellationToken ct)
  {
    try
    {
      await _notifier.NotificationCreatedAsync(userId.ToString(), notification.ToDto(), ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "SystemHealth: falha ao publicar notificacao {Id} para {UserId}.",
        notification.Id.Value, userId);
    }
  }
}
