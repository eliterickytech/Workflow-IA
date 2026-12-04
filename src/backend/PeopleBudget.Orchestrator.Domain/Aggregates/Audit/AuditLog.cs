using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

/// <summary>
/// Registro estruturado de uma operacao sensivel executada no sistema.
///
/// Acoes esperadas (constantes em <see cref="AuditAction"/>):
/// user_created, user_updated, user_deleted, password_changed,
/// password_reset_by_admin, password_policy_violation,
/// login_success, login_failed.
///
/// IMPORTANTE: senhas (claro ou hash) NUNCA devem ser gravadas em
/// <see cref="Details"/>. Em password_policy_violation, gravar apenas
/// quais regras quebraram, nao o conteudo da senha tentada.
/// </summary>
public class AuditLog
{
  public AuditLogId Id { get; private set; } = default!;
  public string Action { get; private set; } = default!;
  public string ActorUserId { get; private set; } = default!;
  public string ActorEmail { get; private set; } = default!;
  public string? TargetUserId { get; private set; }
  public string? TargetEmail { get; private set; }
  public DateTime Timestamp { get; private set; }
  public Dictionary<string, string> Details { get; private set; } = new();
  public string? IpAddress { get; private set; }
  public string? UserAgent { get; private set; }

  /// <summary>Canal de origem do evento: <c>http</c> ou <c>cli</c>. Null para eventos legados.</summary>
  public string? Channel { get; private set; }

  /// <summary>Categoria derivada (auth/crud/workflow/publish/config/security).</summary>
  public string? Category { get; private set; }

  /// <summary>Resultado do evento: success/failure/denied.</summary>
  public string? Result { get; private set; }

  /// <summary>Payload de entrada da chamada HTTP (request), redigido e truncado.</summary>
  public string? Request { get; private set; }

  /// <summary>Payload de saida da chamada HTTP (response), redigido e truncado.</summary>
  public string? Response { get; private set; }

  /// <summary>Prompt de entrada da execucao de CLI, redigido e truncado.</summary>
  public string? Prompt { get; private set; }

  /// <summary>Saida da execucao de CLI, redigida e truncada.</summary>
  public string? Output { get; private set; }

  /// <summary>Detalhe do erro (HTTP ou CLI) quando o evento falhou.</summary>
  public string? Error { get; private set; }

  /// <summary>Projeto do contexto (RIC-87). Carimbado do claim `projectId` do JWT
  /// no RecordAsync (central). Null quando a acao ocorre fora de um projeto ativo
  /// (ex.: login, antes de o token existir) — visivel so ao Administrador Global.</summary>
  public Guid? ProjectId { get; private set; }

  /// <summary>Metodo HTTP da chamada auditada. Null em evento sem HTTP ou legado.</summary>
  public string? Method { get; private set; }

  /// <summary>Caminho real chamado, com os ids (o <see cref="Action"/> http guarda a rota
  /// normalizada, que agrupa mas nao diz QUAL execucao/agente foi tocado).</summary>
  public string? Path { get; private set; }

  /// <summary>Caminho normalizado (ids trocados por {id}), para agrupar chamadas iguais.</summary>
  public string? RouteTemplate { get; private set; }

  /// <summary>Query string redigida, sem o '?'.</summary>
  public string? QueryString { get; private set; }

  /// <summary>Status HTTP da resposta.</summary>
  public int? StatusCode { get; private set; }

  /// <summary>Duracao da chamada, em milissegundos.</summary>
  public long? DurationMs { get; private set; }

  /// <summary>Perfil(is) do ator no projeto ativo (codes: desenvolvedor, administrador...).</summary>
  public List<string>? ActorRoles { get; private set; }

  /// <summary>Tipo da entidade afetada (execution, agent, user...). Complementa o
  /// <see cref="TargetUserId"/>, que so cobre usuario.</summary>
  public string? TargetType { get; private set; }

  /// <summary>Id da entidade afetada.</summary>
  public string? TargetId { get; private set; }

  /// <summary>Nome legivel da entidade afetada.</summary>
  public string? TargetLabel { get; private set; }

  /// <summary>Execucao que originou a acao.</summary>
  public string? OriginExecutionId { get; private set; }

  /// <summary>Chave da ISSUE que originou a acao (ex.: RIC-282), em maiusculas: e a chave do
  /// filtro por ISSUE da tela.</summary>
  public string? OriginIssueKey { get; private set; }

  /// <summary>Titulo da ISSUE que originou a acao.</summary>
  public string? OriginIssueTitle { get; private set; }

  private AuditLog() { }

  /// <summary>
  /// Normaliza o contexto HTTP antes de gravar: apara textos, limita caminho/query, redige a
  /// query, poe a chave da ISSUE em maiusculas e remove perfis repetidos. Usado na criacao e no
  /// enriquecimento posterior do evento (repositorio), para os dois caminhos gravarem igual.
  /// </summary>
  public static AuditHttpSnapshot NormalizeHttp(AuditHttpSnapshot http)
  {
    static string? Clean(string? value, int max = 512)
    {
      if (string.IsNullOrWhiteSpace(value)) return null;
      var trimmed = value.Trim();
      return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    var roles = http.ActorRoles?
      .Where(r => !string.IsNullOrWhiteSpace(r))
      .Select(r => r.Trim().ToLowerInvariant())
      .Distinct(StringComparer.Ordinal)
      .ToList();

    return http with
    {
      Method = Clean(http.Method, 16)?.ToUpperInvariant(),
      Path = Clean(http.Path, AuditHttpInference.MaxPathLength),
      RouteTemplate = Clean(http.RouteTemplate, AuditHttpInference.MaxPathLength),
      QueryString = AuditHttpInference.RedactQuery(http.QueryString),
      DurationMs = http.DurationMs is < 0 ? 0 : http.DurationMs,
      ActorRoles = roles is { Count: > 0 } ? roles : null,
      TargetType = Clean(http.TargetType, 64)?.ToLowerInvariant(),
      TargetId = Clean(http.TargetId, 128),
      TargetLabel = Clean(http.TargetLabel),
      OriginExecutionId = Clean(http.OriginExecutionId, 64),
      OriginActivityId = Clean(http.OriginActivityId, 64),
      OriginIssueKey = Clean(http.OriginIssueKey, 64)?.ToUpperInvariant(),
      OriginIssueTitle = Clean(http.OriginIssueTitle),
    };
  }

  private void ApplyHttp(AuditHttpSnapshot? http)
  {
    if (http is null) return;
    var n = NormalizeHttp(http);
    Method = n.Method;
    Path = n.Path;
    RouteTemplate = n.RouteTemplate;
    QueryString = n.QueryString;
    StatusCode = n.StatusCode;
    DurationMs = n.DurationMs;
    ActorRoles = n.ActorRoles?.ToList();
    TargetType = n.TargetType;
    TargetId = n.TargetId;
    TargetLabel = n.TargetLabel;
    OriginExecutionId = n.OriginExecutionId;
    OriginIssueKey = n.OriginIssueKey;
    OriginIssueTitle = n.OriginIssueTitle;
  }

  public static AuditLog Create(
    string action,
    string actorUserId,
    string actorEmail,
    string? targetUserId = null,
    string? targetEmail = null,
    IReadOnlyDictionary<string, string>? details = null,
    string? ipAddress = null,
    string? userAgent = null,
    Guid? projectId = null,
    string? channel = null,
    string? category = null,
    string? result = null,
    string? request = null,
    string? response = null,
    string? prompt = null,
    string? output = null,
    string? error = null,
    AuditHttpSnapshot? http = null)
  {
    if (string.IsNullOrWhiteSpace(action))
      throw new ArgumentException("Action is required.", nameof(action));
    if (string.IsNullOrWhiteSpace(actorUserId))
      throw new ArgumentException("ActorUserId is required.", nameof(actorUserId));
    if (string.IsNullOrWhiteSpace(actorEmail))
      throw new ArgumentException("ActorEmail is required.", nameof(actorEmail));

    var dict = new Dictionary<string, string>();
    if (details != null)
    {
      foreach (var kv in details)
      {
        var key = (kv.Key ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(key)) continue;
        var lower = key.ToLowerInvariant();
        if (lower.Contains("password") || lower.Contains("senha") ||
            lower.Contains("hash") || lower.Contains("token") ||
            lower.Contains("secret") || lower.Contains("apikey"))
        {
          continue;
        }
        dict[key] = kv.Value ?? string.Empty;
      }
    }

    var log = new AuditLog
    {
      Id = AuditLogId.CreateNew(),
      Action = action.Trim(),
      ActorUserId = actorUserId.Trim(),
      ActorEmail = actorEmail.Trim().ToLowerInvariant(),
      TargetUserId = string.IsNullOrWhiteSpace(targetUserId) ? null : targetUserId.Trim(),
      TargetEmail = string.IsNullOrWhiteSpace(targetEmail) ? null : targetEmail.Trim().ToLowerInvariant(),
      Timestamp = DateTime.UtcNow,
      Details = dict,
      IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
      UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim(),
      ProjectId = projectId,
      Channel = string.IsNullOrWhiteSpace(channel) ? null : channel.Trim().ToLowerInvariant(),
      Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim().ToLowerInvariant(),
      Result = string.IsNullOrWhiteSpace(result) ? null : result.Trim().ToLowerInvariant(),
      Request = AuditPayload.Sanitize(request),
      Response = AuditPayload.Sanitize(response),
      Prompt = AuditPayload.Sanitize(prompt),
      Output = AuditPayload.Sanitize(output),
      Error = AuditPayload.Sanitize(error),
    };
    log.ApplyHttp(http);
    return log;
  }
}

/// <summary>
/// Constantes de acao do audit log.
/// Adicionar novas acoes aqui para garantir consistencia entre handlers.
/// </summary>
public static class AuditAction
{
  public const string UserCreated = "user_created";
  public const string UserUpdated = "user_updated";
  public const string UserDeleted = "user_deleted";
  public const string PasswordChanged = "password_changed";
  public const string PasswordResetByAdmin = "password_reset_by_admin";
  public const string PasswordPolicyViolation = "password_policy_violation";
  public const string LoginSuccess = "login_success";
  public const string LoginFailed = "login_failed";
  public const string AccountLocked = "account_locked";
  public const string AccountUnlocked = "account_unlocked";

  public const string WorkflowActivityStarted = "workflow_activity_started";
  public const string WorkflowStepStarted = "workflow_step_started";
  public const string WorkflowStepEnded = "workflow_step_ended";
  public const string WorkflowStepRetried = "workflow_step_retried";
  public const string WorkflowActivityCompleted = "workflow_activity_completed";
  public const string WorkflowActivityFailed = "workflow_activity_failed";

  public const string CliExecution = "cli.execution";
}
