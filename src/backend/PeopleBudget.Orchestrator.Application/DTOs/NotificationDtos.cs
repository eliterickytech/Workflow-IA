namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>
/// Projecao de uma notificacao para o sino do Portal Admin (RIC-96). Category e
/// exposta como string (nome do enum), igual as demais DTOs que expoem enums.
/// <see cref="ActionRoute"/> (RIC-280) e a rota do Portal para onde o clique leva; null =
/// clicar so marca como lida.
/// </summary>
public record NotificationDto(
  string Id,
  string ProjectId,
  string UserId,
  string Title,
  string Content,
  string Category,
  bool IsRead,
  DateTime CreatedAt,
  DateTime UpdatedAt,
  string? ActionRoute = null);

/// <summary>Resumo do sino: pagina de notificacoes + total de nao lidas (badge).</summary>
public record NotificationsSummaryDto(
  IReadOnlyList<NotificationDto> Items,
  int Total,
  int UnreadCount,
  int Page,
  int PageSize);
