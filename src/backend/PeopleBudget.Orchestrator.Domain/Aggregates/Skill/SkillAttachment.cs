using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

/// <summary>
/// Arquivo auxiliar de uma skill (RIC-281): <c>template.md</c>, <c>references/*.md</c>,
/// <c>agents/openai.yaml</c>. Texto, caminho relativo a pasta da skill, separador <c>/</c>.
///
/// <para>Existe porque a pasta da skill deixou de ser versionada em git e passou a ser
/// projecao do banco por projeto. O <c>SKILL.md</c> ja vivia em <c>Skill.Content</c>; os
/// arquivos ao lado dele nao viviam em lugar nenhum — e sem eles a skill
/// <c>weekly-leader-report</c> perderia o template do relatorio e a
/// <c>tdn-business-rules-extractor</c> perderia o modelo de pagina.</para>
/// </summary>
public sealed class SkillAttachment
{
  /// <summary>Caminho relativo a pasta da skill, com <c>/</c> (ex.: <c>references/sonar.md</c>).</summary>
  public string Path { get; private set; } = default!;

  /// <summary>Conteudo em texto (UTF-8). Binario nao e anexo: nao ha familia de sync para ele.</summary>
  public string Content { get; private set; } = default!;

  private SkillAttachment() { }

  public SkillAttachment(string path, string content)
  {
    Path = Normalize(path);
    Content = content ?? string.Empty;
  }

  /// <summary>Caminho relativo, sem subida de diretorio e sem o proprio <c>SKILL.md</c>, que e o conteudo.</summary>
  public static string Normalize(string path)
  {
    if (string.IsNullOrWhiteSpace(path))
      throw new DomainException("Anexo de skill exige o caminho relativo.");

    var normalized = path.Trim().Replace('\\', '/').TrimStart('/');
    if (normalized.Length == 0 || normalized.Split('/').Any(segment => segment is "" or "." or ".."))
      throw new DomainException($"Caminho de anexo invalido: '{path}'.");
    if (string.Equals(normalized, "SKILL.md", StringComparison.OrdinalIgnoreCase))
      throw new DomainException("SKILL.md e o conteudo da skill, nao um anexo.");

    return normalized;
  }
}
