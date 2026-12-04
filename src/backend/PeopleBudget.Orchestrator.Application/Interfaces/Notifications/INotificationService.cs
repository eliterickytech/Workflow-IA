using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Notifications;

/// <summary>
/// Cria notificacoes para um usuario (RIC-96): persiste na collection `notifications`
/// e faz push em tempo real ao destinatario. Chamado internamente pelos gatilhos do
/// orquestrador (ex.: fim de atividade), nao por acao direta do usuario.
///
/// <para>Desde a RIC-280 tambem concentra a notificacao DEDUPLICADA por origem
/// (<c>SourceKey</c>): uma ativa por (usuario, origem), atualizada em vez de recriada, e
/// apagada quando a condicao se resolve. Antes essa logica estava copiada em dois lugares
/// (saude do sistema e pre-requisitos); aqui ela vira uma porta so.</para>
/// </summary>
public interface INotificationService
{
  Task<NotificationDto> NotifyAsync(
    Guid userId,
    Guid projectId,
    string title,
    string content,
    ENotificationCategory category,
    CancellationToken ct = default);

  /// <summary>Notificacao pontual com rota de destino: clicar no sino leva o usuario para
  /// <paramref name="actionRoute"/> (rota do Portal, ex.: <c>/sync</c>).</summary>
  Task<NotificationDto> NotifyAsync(
    Guid userId,
    Guid projectId,
    string title,
    string content,
    ENotificationCategory category,
    string? actionRoute,
    CancellationToken ct = default);

  /// <summary>
  /// Garante UMA notificacao ativa por (usuario, origem): cria se nao existir, atualiza
  /// titulo/corpo/rota se mudaram, nao faz nada se e igual. Nao mexe em "lida" ao atualizar,
  /// para nao re-badgear o sino a cada recalculo.
  /// </summary>
  Task UpsertBySourceAsync(
    Guid userId,
    Guid projectId,
    string sourceKey,
    string title,
    string content,
    ENotificationCategory category,
    string? actionRoute = null,
    CancellationToken ct = default);

  /// <summary>Desativa as notificacoes ativas de uma origem: de um usuario, ou de todos quando
  /// <paramref name="userId"/> e nulo. Retorna quantas foram desativadas.</summary>
  Task<int> ClearBySourceAsync(string sourceKey, Guid? userId = null, CancellationToken ct = default);
}
