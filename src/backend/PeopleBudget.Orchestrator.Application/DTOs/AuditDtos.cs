namespace PeopleBudget.Orchestrator.Application.DTOs;

public record AuditLogDto(
  string Id,
  string Action,
  string ActorUserId,
  string ActorEmail,
  string? TargetUserId,
  string? TargetEmail,
  DateTime Timestamp,
  IReadOnlyDictionary<string, string> Details,
  string? IpAddress,
  string? UserAgent,
  string? Channel,
  string? Category,
  string? Result,
  string? Request,
  string? Response,
  string? Prompt,
  string? Output,
  string? Error,
  /// <summary>Metodo HTTP da chamada auditada.</summary>
  string? Method = null,
  /// <summary>Caminho real, com os ids.</summary>
  string? Path = null,
  /// <summary>Caminho normalizado ({id}), para agrupar.</summary>
  string? RouteTemplate = null,
  /// <summary>Query string redigida.</summary>
  string? QueryString = null,
  /// <summary>Status HTTP da resposta.</summary>
  int? StatusCode = null,
  /// <summary>Duracao em milissegundos.</summary>
  long? DurationMs = null,
  /// <summary>Perfil(is) do ator no projeto ativo (codes).</summary>
  IReadOnlyList<string>? ActorRoles = null,
  /// <summary>Tipo da entidade afetada (execution, agent, user...).</summary>
  string? TargetType = null,
  /// <summary>Id da entidade afetada.</summary>
  string? TargetId = null,
  /// <summary>Nome legivel da entidade afetada.</summary>
  string? TargetLabel = null,
  /// <summary>Execucao que originou a acao (link na tela).</summary>
  string? OriginExecutionId = null,
  /// <summary>Chave da ISSUE de origem.</summary>
  string? OriginIssueKey = null,
  /// <summary>Titulo da ISSUE de origem.</summary>
  string? OriginIssueTitle = null);

/// <summary>Contagens agregadas para os KPIs da tela Audit Logs.</summary>
public record AuditSummaryDto(
  int Today,
  int Failures,
  int Denied,
  int Sensitive,
  int Total);
