namespace PeopleBudget.Orchestrator.Application.DTOs;

/// <summary>Solicitacao de acesso via pagina escopada pela area (`/workflow/{slug}`).
/// O `Slug` resolve a area no backend — o cliente nunca informa o areaId.</summary>
public record CreateAccessRequestRequest(
  string Slug,
  string Email,
  string DisplayName,
  string? Justification = null);

/// <summary>Retorno da criacao de uma solicitacao (protocolo para o solicitante).</summary>
public record AccessRequestResult(
  string Id,
  string Email,
  string DisplayName,
  string Status);

/// <summary>Item da fila de aprovacao (visao do admin da area).</summary>
public record AccessRequestDto(
  string Id,
  string? UserId,
  string Email,
  string DisplayName,
  string AreaId,
  string? AreaName,
  string? Justification,
  string Status,
  string? DecidedBy,
  DateTime? DecidedAt,
  string? DecisionReason,
  DateTime CreatedAt);

/// <summary>Corpo opcional da recusa (motivo mostrado ao solicitante).</summary>
public record RejectAccessRequestBody(string? Reason = null);
