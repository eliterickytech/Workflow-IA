using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Events;
using PeopleBudget.Orchestrator.Application.Models.Events;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Events;

namespace PeopleBudget.Orchestrator.Application.EventHandlers;

/// <summary>
/// Avisa no sino quando uma execucao termina.
///
/// <para>Antes disso nao havia aviso nenhum de execucao: as notificacoes existentes cobriam
/// saude de catalogo, saude do indice e preflight. Quem disparava um workflow e saia da tela so
/// descobria o desfecho voltando e olhando — e workflow que falha nos primeiros passos podia
/// ficar horas sem ninguem saber.</para>
///
/// <para>Notifica tambem o sucesso, e nao so a falha, porque a execucao e longa por natureza:
/// o operador dispara e vai fazer outra coisa. A categoria distingue os dois no sino.</para>
///
/// <para>Sem <c>ProjectId</c> ou sem <c>OwnerUserId</c> valido nao ha destinatario, e o handler
/// sai em silencio — e o caso das execucoes de tracking abertas por ferramenta externa.</para>
/// </summary>
public sealed class WorkflowCompletedNotificationHandler
  : INotificationHandler<DomainEventNotification<WorkflowCompletedEvent>>
{
  private readonly INotificationService _notifications;
  private readonly ILogger<WorkflowCompletedNotificationHandler> _logger;

  public WorkflowCompletedNotificationHandler(
    INotificationService notifications,
    ILogger<WorkflowCompletedNotificationHandler> logger)
  {
    _notifications = notifications;
    _logger = logger;
  }

  /// <inheritdoc />
  public async Task Handle(
    DomainEventNotification<WorkflowCompletedEvent> notification,
    CancellationToken cancellationToken)
  {
    var evento = notification.DomainEvent;

    if (evento.ProjectId is not { } projectId) return;
    if (!Guid.TryParse(evento.OwnerUserId, out var userId) || userId == Guid.Empty) return;

    var falhou = evento.Status.StartsWith("Failed", StringComparison.OrdinalIgnoreCase)
      || evento.Status.Contains("Cancel", StringComparison.OrdinalIgnoreCase)
      || evento.Status.Contains("Reject", StringComparison.OrdinalIgnoreCase);

    var atividade = string.IsNullOrWhiteSpace(evento.Activity) ? "sem ISSUE" : evento.Activity;

    var titulo = falhou
      ? $"Execucao encerrada sem sucesso: {atividade}"
      : $"Execucao concluida: {atividade}";

    var conteudo = falhou
      ? $"A execucao terminou como '{evento.Status}'. Custo acumulado ate a parada: "
        + $"US$ {evento.TotalCostUsd:F2}. Abra a execucao para ver em qual passo parou."
      : $"A execucao terminou com sucesso. Custo total: US$ {evento.TotalCostUsd:F2}.";

    await _notifications.NotifyAsync(
      userId,
      projectId,
      titulo,
      conteudo,
      falhou ? ENotificationCategory.Error : ENotificationCategory.Success,
      cancellationToken);

    _logger.LogInformation(
      "Notificacao de fim de execucao {ExecutionId} enviada para {UserId} (status {Status}).",
      evento.ExecutionId, userId, evento.Status);
  }
}
