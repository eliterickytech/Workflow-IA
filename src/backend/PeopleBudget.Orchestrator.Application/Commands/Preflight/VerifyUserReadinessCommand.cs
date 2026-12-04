using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Queries.Preflight;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using NotificationAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Notification.Notification;

namespace PeopleBudget.Orchestrator.Application.Commands.Preflight;

/// <summary>
/// Estado de prontidao da LLM padrao do usuario, apurado do snapshot
/// <c>users.llmProviders</c> (fonte unica compartilhada com a tela IA &amp;
/// Integracoes e o semaforo do header).
/// </summary>
public record VerifyReadinessResult(
  bool HasDefault,
  string? ProviderName,
  bool Installed,
  bool? Authenticated,
  bool Ready);

/// <summary>
/// Verificacao pos-login (fonte unica). Re-sonda a CLI da LLM padrao e GRAVA o resultado
/// no snapshot (write-back) — assim header, IA &amp; Integracoes e a notificacao leem o MESMO
/// valor. Concilia no sino: cria a pendencia quando um pre-requisito nao esta aderente
/// (runtime base ou LLM padrao) e a remove quando resolve. Substitui o antigo banner de topo.
///
/// <para>Verificacao de FUNDO: nao forca smoke (chamada real de LLM) quando ja existe
/// autenticacao verificada e recente, e so acusa "indisponivel" com VEREDITO negativo —
/// CLI ausente ou sessao verificada como nao autenticada. "Nao verificavel" (copilot guarda
/// o token no credential store do Windows) nao e queda: acusar ali fazia o semaforo do header
/// piscar vermelho a cada carga de tela mesmo com a CLI respondendo.</para>
/// </summary>
public record VerifyUserReadinessCommand : IRequest<VerifyReadinessResult>;

public sealed class VerifyUserReadinessCommandHandler
  : IRequestHandler<VerifyUserReadinessCommand, VerifyReadinessResult>
{
  public const string RuntimeSource = "prereq-runtime";
  public const string DefaultLlmSource = "prereq-llm-default";
  public const string ToolPathsSource = "prereq-toolpaths";

  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly ILlmProviderCliStatusService _cliStatus;
  private readonly IMediator _mediator;
  private readonly INotificationRepository _notifications;
  private readonly INotificationNotifier _notifier;

  public VerifyUserReadinessCommandHandler(
    ICurrentUserService currentUser,
    IUserRepository users,
    ILlmProviderCliStatusService cliStatus,
    IMediator mediator,
    INotificationRepository notifications,
    INotificationNotifier notifier)
  {
    _currentUser = currentUser;
    _users = users;
    _cliStatus = cliStatus;
    _mediator = mediator;
    _notifications = notifications;
    _notifier = notifier;
  }

  public async Task<VerifyReadinessResult> Handle(
    VerifyUserReadinessCommand request, CancellationToken ct)
  {
    if (_currentUser.UserId is not Guid userId)
      return new VerifyReadinessResult(false, null, false, null, false);

    var user = await _users.GetByIdAsync(new UserId(userId), ct);
    var projectId = _currentUser.ActiveProjectId
      ?? user?.Projects.FirstOrDefault()?.ProjectId.Value
      ?? Guid.Empty;

    await ReconcileRuntimeAsync(userId, projectId, ct);

    if (user is not null && user.ResolvedToolPaths.Count == 0)
      await UpsertAsync(userId, projectId, ToolPathsSource,
        "Configure os caminhos das ferramentas",
        "O orquestrador precisa dos caminhos das CLIs/runtime nesta maquina para executar. "
        + "Preencha em Configuracao pessoal > Ambiente.",
        ENotificationCategory.Warning, ct);
    else
      await ClearAsync(userId, ToolPathsSource, ct);

    var defaultId = user?.DefaultLlmProviderId?.Value;
    if (defaultId is not Guid providerId)
    {
      await UpsertAsync(userId, projectId, DefaultLlmSource,
        "Escolha uma LLM padrao",
        "Voce ainda nao escolheu uma LLM padrao (obrigatoria para usar os agentes). "
        + "Defina em Configuracao pessoal > IA & Integracoes.",
        ENotificationCategory.Warning, ct);
      return new VerifyReadinessResult(false, null, false, null, false);
    }

    var status = await _cliStatus.ReprobeAsync(providerId, projectId, forceSmoke: false, ct);
    if (status is null)
    {
      await ClearAsync(userId, DefaultLlmSource, ct);
      return new VerifyReadinessResult(true, null, false, null, false);
    }

    var ready = status.HasApiToken || (status.Installed && status.Authenticated == true);
    var down = !status.Installed || status.Authenticated == false;

    if (down && !status.HasApiToken)
    {
      var reason = !status.Installed
        ? $"A CLI da sua LLM padrao ({status.DisplayName}) nao esta instalada nesta maquina."
        : $"A sua LLM padrao ({status.DisplayName}) nao esta autenticada.";
      await UpsertAsync(userId, projectId, DefaultLlmSource,
        "LLM padrao indisponivel",
        reason + " Ajuste em Configuracao pessoal > IA & Integracoes.",
        ENotificationCategory.Warning, ct);
    }
    else
    {
      await ClearAsync(userId, DefaultLlmSource, ct);
    }

    return new VerifyReadinessResult(true, status.DisplayName, status.Installed, status.Authenticated, ready);
  }

  /// <summary>Concilia o runtime base (Node/.NET SDK/WebView2): pendencia quando
  /// algo obrigatorio falta, resolvida quando tudo esta presente.</summary>
  private async Task ReconcileRuntimeAsync(Guid userId, Guid projectId, CancellationToken ct)
  {
    var basePf = await _mediator.Send(new GetBasePreflightQuery(), ct);
    var missing = basePf.Items.Where(i => !i.Present).Select(i => i.Key).ToList();
    if (missing.Count == 0)
    {
      await ClearAsync(userId, RuntimeSource, ct);
      return;
    }

    await UpsertAsync(userId, projectId, RuntimeSource,
      "Pre-requisitos do ambiente pendentes",
      $"Faltam: {string.Join(", ", missing)}. Instale/atualize para o orquestrador funcionar.",
      ENotificationCategory.Warning, ct);
  }

  /// <summary>Uma notificacao ativa por (usuario, origem): cria se nao existe,
  /// atualiza a mensagem se mudou — mesma regra do SystemHealthNotifier.</summary>
  private async Task UpsertAsync(
    Guid userId, Guid projectId, string sourceKey,
    string title, string content, ENotificationCategory category, CancellationToken ct)
  {
    if (projectId == Guid.Empty) return;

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

  /// <summary>Desativa a notificacao ativa de uma origem para o usuario (condicao resolvida).</summary>
  private async Task ClearAsync(Guid userId, string sourceKey, CancellationToken ct)
  {
    var existing = await _notifications.GetActiveBySourceAsync(userId, sourceKey, ct);
    if (existing is null) return;
    existing.Deactivate();
    await _notifications.UpdateAsync(existing, ct);
  }

  private async Task PushBestEffortAsync(Guid userId, NotificationAggregate notification, CancellationToken ct)
  {
    try
    {
      await _notifier.NotificationCreatedAsync(userId.ToString(), notification.ToDto(), ct);
    }
    catch
    {
      await Task.CompletedTask;
    }
  }
}
