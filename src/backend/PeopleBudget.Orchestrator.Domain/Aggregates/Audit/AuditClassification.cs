using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

/// <summary>Canais de origem de um evento de auditoria.</summary>
public static class AuditChannel
{
  public const string Http = "http";
  public const string Cli = "cli";
}

/// <summary>Resultados possiveis de um evento de auditoria.</summary>
public static class AuditResult
{
  public const string Success = "success";
  public const string Failure = "failure";
  public const string Denied = "denied";
}

/// <summary>Categorias de um evento de auditoria (espelham a tela Audit Logs).</summary>
public static class AuditCategory
{
  public const string Auth = "auth";
  public const string Crud = "crud";
  public const string Workflow = "workflow";
  public const string Publish = "publish";
  public const string Config = "config";
  public const string Security = "security";
}

/// <summary>
/// Redige segredos conhecidos em textos livres (payloads de request/response,
/// prompt/saida de CLI) antes de gravar na trilha de auditoria: Bearer, pares
/// chave=valor sensiveis e credencial embutida em connection string ou URL
/// (<c>mongodb://usuario:senha@host</c>, <c>Password=...;</c>, <c>AccountKey=...</c>).
/// </summary>
public static class AuditSecretRedactor
{
  private static readonly Regex BearerPattern =
    new(@"(?i)\b(bearer)\s+[A-Za-z0-9._~+/=\-]+", RegexOptions.Compiled);

  private static readonly Regex KeyValuePattern =
    new(@"(?i)(""?(?:password|passwd|pwd|senha|token|secret|api[_-]?key|apikey|pat|authorization|cookie|accountkey|sharedaccesskey|connection[_-]?string)""?\s*[:=]\s*""?)([^""\s,&;}]+)",
      RegexOptions.Compiled);

  private static readonly Regex UriCredentialPattern =
    new(@"(?i)\b([a-z][a-z0-9+.\-]*://[^:/\s""@]+:)[^@/\s""]+@", RegexOptions.Compiled);

  /// <summary>Substitui tokens Bearer, valores de chaves sensiveis e senha de URL por marcador.</summary>
  public static string Redact(string value)
  {
    if (string.IsNullOrEmpty(value)) return value;
    var redacted = BearerPattern.Replace(value, "$1 ***");
    redacted = UriCredentialPattern.Replace(redacted, "$1***@");
    redacted = KeyValuePattern.Replace(redacted, "$1***");
    return redacted;
  }
}

/// <summary>
/// Redige e trunca um payload de auditoria para um tamanho seguro. JSON passa pela redacao
/// estrutural (<see cref="AuditJsonRedactor"/>, recursiva); JSON incompleto e omitido para
/// nao expor valores que uma regex parcial deixaria passar. Texto livre passa por
/// <see cref="AuditSecretRedactor"/>. A redacao vem ANTES do corte.
/// </summary>
public static class AuditPayload
{
  /// <summary>Tamanho maximo de um payload gravado (16 KB por campo).</summary>
  public const int MaxLength = 16384;

  /// <summary>Marcador anexado ao payload cortado.</summary>
  public const string TruncationMarker = "\n...[truncado]";

  /// <summary>Retorna o payload redigido e truncado, ou null quando vazio.</summary>
  public static string? Sanitize(string? value)
  {
    if (string.IsNullOrEmpty(value)) return null;
    var trimmed = value.TrimStart();
    string? redacted = null;
    if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
      redacted = AuditJsonRedactor.TryRedact(value) ?? "[JSON incompleto ou invalido: conteudo omitido]";
    redacted ??= AuditSecretRedactor.Redact(value);
    if (redacted.Length > MaxLength)
      redacted = string.Concat(redacted.AsSpan(0, MaxLength), TruncationMarker);
    return redacted;
  }
}

/// <summary>
/// Classificacao pura de eventos de auditoria: deriva categoria e resultado a
/// partir do <c>action</c> e do contexto (status HTTP). Reaproveitada pelo
/// servico de auditoria e pelo middleware de captura.
/// </summary>
public static class AuditClassifier
{
  /// <summary>Deriva a categoria a partir do nome da acao.</summary>
  public static string Categorize(string? action)
  {
    var a = (action ?? string.Empty).ToLowerInvariant();
    if (a.Contains("role") || a.Contains("password") || a.Contains("senha") ||
        a.Contains("lock") || a.Contains("permission") || a.Contains("denied") ||
        a.Contains("forbidden") || a.Contains("violation"))
      return AuditCategory.Security;
    if (a.StartsWith("login") || a.Contains("login") || a.Contains("logout") ||
        a.StartsWith("account") || a.StartsWith("auth"))
      return AuditCategory.Auth;
    if (a.Contains("publish") || a.Contains("approved") || a.StartsWith("sdd"))
      return AuditCategory.Publish;
    if (a.StartsWith("workflow") || a.StartsWith("execution") || a.Contains("step") || a.Contains("cli."))
      return AuditCategory.Workflow;
    if (a.Contains("config") || a.Contains("provider") || a.Contains("mcp") ||
        a.Contains("rag") || a.Contains("settings") || a.Contains("catalog"))
      return AuditCategory.Config;
    return AuditCategory.Crud;
  }

  /// <summary>Deriva o resultado a partir do status HTTP.</summary>
  public static string ResultFromStatus(int statusCode)
  {
    if (statusCode == 401 || statusCode == 403) return AuditResult.Denied;
    if (statusCode >= 400) return AuditResult.Failure;
    return AuditResult.Success;
  }

  /// <summary>Deriva o resultado a partir do nome da acao (eventos sem status).</summary>
  public static string ResultFromAction(string? action)
  {
    var a = (action ?? string.Empty).ToLowerInvariant();
    if (a.Contains("unlock")) return AuditResult.Success;
    if (a.Contains("denied") || a.Contains("forbidden") || a.Contains("locked") ||
        a.Contains("violation") || a.Contains("unauthorized"))
      return AuditResult.Denied;
    if (a.Contains("failed") || a.Contains("error") || a.Contains("reject"))
      return AuditResult.Failure;
    return AuditResult.Success;
  }
}
