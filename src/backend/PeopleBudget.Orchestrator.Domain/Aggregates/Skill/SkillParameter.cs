namespace PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

/// <summary>
/// Parametro declarado de uma skill. <c>Source</c> identifica a ORIGEM do
/// valor na auto-invocacao pre-execucao (ver
/// <see cref="SkillParameterSources"/>) — metadado que substitui a inferencia
/// hardcoded por nome de parametro (RIC-61 I5); null cai no fallback legado
/// por nome ate a UI de skills expor o campo.
/// </summary>
public record SkillParameter(
  string Name,
  string Type,
  bool Required,
  string? DefaultValue = null,
  string? Description = null,
  string? Source = null);

/// <summary>
/// Vocabulario de origens de valor para auto-invocacao de skills MCP.
/// Compartilhado entre o resolver de parametros (McpContextCollector) e o
/// backfill da migration M115.
/// </summary>
public static class SkillParameterSources
{
  /// <summary>Codigo da atividade (ex.: issue key).</summary>
  public const string Activity = "activity";

  /// <summary>Clausula JQL montada a partir do codigo da atividade.</summary>
  public const string ActivityJql = "activity-jql";

  /// <summary>Contexto textual da atividade (cai no codigo se vazio).</summary>
  public const string ActivityContext = "activity-context";

  /// <summary>Primeiro projeto da execucao.</summary>
  public const string Project = "project";

  /// <summary>Branch de trabalho do workspace (cai no DefaultValue).</summary>
  public const string WorkingBranch = "working-branch";

  /// <summary>Branch alvo de PR (DefaultValue, senao "dev").</summary>
  public const string TargetBranch = "target-branch";

  /// <summary>Sempre o DefaultValue declarado do parametro.</summary>
  public const string Default = "default";
}
