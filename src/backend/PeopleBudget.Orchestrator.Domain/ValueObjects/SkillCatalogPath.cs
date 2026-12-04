namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

/// <summary>
/// Onde uma skill e projetada no disco (RIC-281): <c>.ai/&lt;slug&gt;/skills/&lt;nome&gt;/</c>, por
/// projeto. Ate a RIC-280 o caminho era <c>.ai/_shared/skills/&lt;nome&gt;/</c>, unico para todos
/// os projetos — e por isso um projeto Jira recebia a skill do Linear.
///
/// <para>Uma funcao so para o sync, o runner dos harnesses, o prompt do agente, o envelope do
/// workspace e o <c>config.json</c>: cada um que montasse o caminho por conta propria seria um
/// lugar a mais para divergir quando a convencao mudar de novo.</para>
/// </summary>
public static class SkillCatalogPath
{
  public const string SkillsFolderName = "skills";
  public const string SkillFileName = "SKILL.md";

  /// <summary>Pasta da skill no projeto, relativa a raiz do repositorio, com <c>/</c>.</summary>
  public static string Folder(string projectSlug, string skillName)
    => $".ai/{Require(projectSlug, nameof(projectSlug))}/{SkillsFolderName}/{Require(skillName, nameof(skillName))}";

  /// <summary>Caminho do SKILL.md no projeto, relativo a raiz do repositorio.</summary>
  public static string SkillFile(string projectSlug, string skillName)
    => $"{Folder(projectSlug, skillName)}/{SkillFileName}";

  /// <summary>Caminho de um anexo da skill no projeto, relativo a raiz do repositorio.</summary>
  public static string AttachmentFile(string projectSlug, string skillName, string attachmentPath)
    => $"{Folder(projectSlug, skillName)}/{attachmentPath.Replace('\\', '/').TrimStart('/')}";

  /// <summary>Pasta de skills do projeto, relativa a raiz do repositorio.</summary>
  public static string ProjectFolder(string projectSlug)
    => $".ai/{Require(projectSlug, nameof(projectSlug))}/{SkillsFolderName}";

  private static string Require(string value, string parameter)
    => string.IsNullOrWhiteSpace(value)
      ? throw new ArgumentException("Valor obrigatorio para montar o caminho da skill.", parameter)
      : value.Trim();
}
