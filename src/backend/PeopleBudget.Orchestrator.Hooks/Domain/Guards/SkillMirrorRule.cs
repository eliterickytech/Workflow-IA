namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: skill se edita em UM lugar so — o cadastro no Portal, que o sync projeta em
/// <c>.ai/&lt;slug&gt;/skills/</c> por projeto (RIC-281).
///
/// <para><c>.claude/skills</c>, <c>.github/skills</c> e <c>.agents/skills</c> (Codex e Gemini) sao MATERIALIZADAS pelo processo
/// `skills` do sync de ambiente e ficam fora do versionamento — existem no disco, nao no
/// repositorio. Escrever la e trabalho perdido no proximo sync; e se a copia acabar
/// rastreada, ela volta por cima do canon num merge posterior. Foi o que aconteceu com a
/// `git-branch-setup` na RIC-227.</para>
///
/// <para><c>.codex/skills</c> e <c>.gemini/skills</c> nao sao materializadas por ninguem:
/// Codex e Gemini leem <c>.agents/skills</c>. Estao na lista para que uma pasta dessas nao
/// volte a nascer por engano.</para>
///
/// <para>PURA: (filePath) -> HookDecision.</para>
/// </summary>
public static class SkillMirrorRule
{
  private static readonly string[] MirrorDirectories =
  [
    ".claude/skills/",
    ".github/skills/",
    ".agents/skills/",
    ".codex/skills/",
    ".gemini/skills/",
  ];

  /// <summary>Fallback embutido do template block-mirror-write.md.
  /// Vars: {{FILE_PATH}}, {{MIRROR}}, {{SKILL}}.</summary>
  public const string DefaultBlockTemplate =
    "[skill_mirror_guard] '{{FILE_PATH}}' esta em '{{MIRROR}}', que e pasta MATERIALIZADA.\n" +
    "Skill se edita em um lugar so: o cadastro no Portal, projetado em .ai/<slug>/skills/{{SKILL}}/SKILL.md.\n" +
    "O que voce escrever aqui se perde no proximo sync de ambiente — e se a copia for\n" +
    "commitada, um merge futuro devolve a versao velha por cima do canon.";

  public static HookDecision Evaluate(string filePath, string? blockTemplate = null)
  {
    var normalized = filePath.Replace('\\', '/');
    if (!normalized.EndsWith("/SKILL.md", StringComparison.OrdinalIgnoreCase))
      return HookDecision.Allow();

    var mirror = MirrorDirectories.FirstOrDefault(
      dir => normalized.Contains(dir, StringComparison.OrdinalIgnoreCase));
    if (mirror is null)
      return HookDecision.Allow();

    return HookDecision.Block(TemplateText.Substitute(
      blockTemplate ?? DefaultBlockTemplate,
      ("FILE_PATH", filePath),
      ("MIRROR", mirror.TrimEnd('/')),
      ("SKILL", SkillNameOf(normalized, mirror))));
  }

  /// <summary>Nome da skill entre a pasta espelho e o proprio SKILL.md, para a mensagem
  /// apontar o caminho canonico exato em vez de um generico.</summary>
  private static string SkillNameOf(string normalizedPath, string mirror)
  {
    var start = normalizedPath.IndexOf(mirror, StringComparison.OrdinalIgnoreCase) + mirror.Length;
    var rest = normalizedPath[start..];
    var slash = rest.IndexOf('/');
    return slash > 0 ? rest[..slash] : "<nome>";
  }
}
