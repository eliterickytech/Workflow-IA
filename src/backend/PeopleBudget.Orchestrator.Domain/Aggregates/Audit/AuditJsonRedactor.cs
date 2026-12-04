using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

/// <summary>
/// Redacao estrutural de payload JSON para a trilha de auditoria: percorre o documento
/// inteiro (objetos e arrays aninhados) e troca por <see cref="Mask"/> o valor de toda chave
/// sensivel (senha, token, segredo, api key, authorization, cookie, connection string, PAT).
/// Valores de texto das demais chaves passam pelo <see cref="AuditSecretRedactor"/>, que pega
/// Bearer e credencial embutida em connection string ou URL.
///
/// <para>Por que estrutural e nao so regex: a regex so enxerga <c>"password":"x"</c> na mesma
/// linha e com aspas simples de JSON; um segredo em objeto aninhado, com escape ou em array
/// escapava. A regex continua como rede para texto que nao e JSON ou JSON truncado.</para>
///
/// <para>A saida mantem acentos legiveis (<see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>):
/// a tela e em pt-BR e o texto so e exibido, nunca injetado em HTML.</para>
/// </summary>
public static class AuditJsonRedactor
{
  /// <summary>Marcador gravado no lugar do valor sensivel.</summary>
  public const string Mask = "***";

  private static readonly string[] SensitiveFragments =
  {
    "password", "passwd", "pwd", "senha", "secret", "apikey", "authorization", "cookie",
    "connectionstring", "privatekey", "credential", "accesskey", "accountkey", "sharedaccesskey",
  };

  private static readonly JsonSerializerOptions Output = new()
  {
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
  };

  private static readonly JsonDocumentOptions Input = new()
  {
    AllowTrailingCommas = true,
    CommentHandling = JsonCommentHandling.Skip,
    MaxDepth = 64,
  };

  /// <summary>Nome de chave sensivel? Ignora caixa e separadores (api_key, api-key, ApiKey).</summary>
  public static bool IsSensitiveKey(string? key)
    => Classify(key) != KeyKind.Plain;

  /// <summary>
  /// Redige o JSON e devolve o texto compacto, ou <c>null</c> quando o texto nao e JSON
  /// valido (truncado, por exemplo) — quem chama cai na redacao por regex.
  /// </summary>
  public static string? TryRedact(string? json)
  {
    if (string.IsNullOrWhiteSpace(json)) return null;
    JsonNode? root;
    try
    {
      root = JsonNode.Parse(json, documentOptions: Input);
    }
    catch (JsonException)
    {
      return null;
    }
    catch (ArgumentException)
    {
      return null;
    }

    if (root is null) return null;
    if (root is JsonValue value)
      return Redacted(value)?.ToJsonString(Output) ?? root.ToJsonString(Output);

    Walk(root);
    return root.ToJsonString(Output);
  }

  private static void Walk(JsonNode? node)
  {
    switch (node)
    {
      case JsonObject obj:
        foreach (var key in obj.Select(p => p.Key).ToList())
        {
          var child = obj[key];
          if (ShouldMask(key, child))
          {
            obj[key] = Mask;
            continue;
          }

          if (child is JsonValue v)
          {
            if (Redacted(v) is { } replaced) obj[key] = replaced;
          }
          else
          {
            Walk(child);
          }
        }
        break;

      case JsonArray arr:
        for (var i = 0; i < arr.Count; i++)
        {
          if (arr[i] is JsonValue v)
          {
            if (Redacted(v) is { } replaced) arr[i] = replaced;
          }
          else
          {
            Walk(arr[i]);
          }
        }
        break;
    }
  }

  /// <summary>Texto com segredo embutido (Bearer, connection string): devolve o valor
  /// redigido; null quando nao ha o que trocar.</summary>
  private static JsonNode? Redacted(JsonValue value)
  {
    if (value.GetValueKind() != JsonValueKind.String) return null;
    var text = value.GetValue<string>();
    var redacted = AuditSecretRedactor.Redact(text);
    return string.Equals(redacted, text, StringComparison.Ordinal) ? null : JsonValue.Create(redacted);
  }

  /// <summary>
  /// Mascara o valor da chave sensivel. Excecao: chave "token" com valor numerico ou booleano
  /// (inputTokens, maxTokens, harnessTokenConfigured) — contagem de uso de LLM e flag nao sao
  /// credencial, e esconde-las tira informacao util do log.
  /// </summary>
  private static bool ShouldMask(string key, JsonNode? child)
  {
    if (child is null) return false;
    var kind = Classify(key);
    if (kind == KeyKind.Plain) return false;
    if (kind == KeyKind.TokenLike && child is JsonValue v)
    {
      var valueKind = v.GetValueKind();
      if (valueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
        return false;
    }
    return true;
  }

  private enum KeyKind { Plain, Secret, TokenLike }

  /// <summary>
  /// Classifica a chave normalizada (so letras e digitos, minusculas). PAT (personal access
  /// token do Azure DevOps/GitHub) casa por chave exata ou sufixo (devopsPat): por substring
  /// pegaria "path" e "pattern".
  /// </summary>
  private static KeyKind Classify(string? key)
  {
    if (string.IsNullOrWhiteSpace(key)) return KeyKind.Plain;
    var normalized = new string(key.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
    if (normalized.Length == 0) return KeyKind.Plain;

    foreach (var fragment in SensitiveFragments)
      if (normalized.Contains(fragment, StringComparison.Ordinal))
        return KeyKind.Secret;

    if (normalized == "pat" || normalized.EndsWith("pat", StringComparison.Ordinal)
        || normalized == "jwt" || normalized == "bearer")
      return KeyKind.Secret;

    if (normalized.Contains("token", StringComparison.Ordinal))
      return KeyKind.TokenLike;

    return KeyKind.Plain;
  }
}
