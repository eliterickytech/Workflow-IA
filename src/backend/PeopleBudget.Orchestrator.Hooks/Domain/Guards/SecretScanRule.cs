using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: detecta secrets/logs de senha no TRECHO escrito.
/// 1) Secrets fortes (JWT, AWS key, private key): disparam SEMPRE.
/// 2) Heuristica fraca (password=, mongodb SRV): sujeita a allowlist de
///    placeholder e arquivos de exemplo (.example/.sample/.template).
/// 3) Logs de senha em .cs/.ts/.tsx: Console/_logger/console.log com password|senha|token.
/// PURA: (filePath, editedText) -> HookDecision.
/// </summary>
public static partial class SecretScanRule
{
  [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b")]
  private static partial Regex JwtRegex();

  [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b")]
  private static partial Regex AwsKeyRegex();

  [GeneratedRegex(@"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")]
  private static partial Regex PrivateKeyRegex();

  [GeneratedRegex(@"(?i)(?:password|pwd)\s*=\s*[^;\s""]{4,}")]
  private static partial Regex ConnStringPasswordRegex();

  [GeneratedRegex(@"mongodb(?:\+srv)?://[^:]+:[^@]+@[^/\s]+")]
  private static partial Regex MongoSrvRegex();

  [GeneratedRegex(@"\$\{|\$\(|\{\{|<[^>\s]{0,40}>|x{4,}|change[-_]?me|your[-_]|placeholder|example|redacted|\.\.\.", RegexOptions.IgnoreCase)]
  private static partial Regex PlaceholderRegex();

  [GeneratedRegex(@"(?:Console\.WriteLine|_logger\.\w+|Log\.\w+|console\.log)\s*\([^)]*\b(?:password|senha|token|pwd)\b", RegexOptions.IgnoreCase)]
  private static partial Regex LogPasswordRegex();

  private static readonly HashSet<string> LogExts = new(StringComparer.OrdinalIgnoreCase)
  { ".cs", ".ts", ".tsx", ".js", ".jsx" };

  private static readonly string[] ExampleSuffixes = [".example", ".sample", ".template", ".dist"];

  internal static bool IsExampleFile(string filePath)
  {
    var name = Path.GetFileName(filePath).ToLowerInvariant();
    return ExampleSuffixes.Any(name.EndsWith)
      || name.Contains("example", StringComparison.Ordinal)
      || name.Contains("sample", StringComparison.Ordinal);
  }

  /// <summary>Fallback embutido do template warn-findings.md.
  /// Vars: {{FILE_PATH}}, {{FINDINGS}}.</summary>
  public const string DefaultWarnTemplate =
    "[secret_scan] '{{FILE_PATH}}': o trecho escrito tem potencial vazamento:\n" +
    "{{FINDINGS}}\n" +
    "Revise antes de commit. Use User Secrets / KeyVault / variavel de ambiente.";

  public static HookDecision Evaluate(string filePath, string editedText, string? warnTemplate = null)
  {
    if (string.IsNullOrEmpty(editedText)) return HookDecision.Allow();

    var example = IsExampleFile(filePath);
    var findings = new List<string>();

    if (JwtRegex().IsMatch(editedText)) findings.Add("  - JWT");
    if (AwsKeyRegex().IsMatch(editedText)) findings.Add("  - AWS key");
    if (PrivateKeyRegex().IsMatch(editedText)) findings.Add("  - Private key");

    AddWeakFinding(findings, "Conn string password", ConnStringPasswordRegex().Match(editedText), example);
    AddWeakFinding(findings, "MongoDB SRV", MongoSrvRegex().Match(editedText), example);

    if (LogExts.Contains(Path.GetExtension(filePath)) && LogPasswordRegex().IsMatch(editedText))
      findings.Add("  - Senha/token sendo logado (Console/_logger/console.log)");

    if (findings.Count == 0) return HookDecision.Allow();

    return HookDecision.Warn(TemplateText.Substitute(
      warnTemplate ?? DefaultWarnTemplate,
      ("FILE_PATH", filePath), ("FINDINGS", string.Join("\n", findings))));
  }

  private static void AddWeakFinding(List<string> findings, string label, Match match, bool example)
  {
    if (!match.Success) return;
    if (example || PlaceholderRegex().IsMatch(match.Value)) return;
    findings.Add($"  - {label}");
  }
}
