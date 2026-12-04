using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Guards;

/// <summary>
/// Skill se edita em UM lugar so (RIC-227, Frente 16).
///
/// As pastas dos harness sao materializadas pelo sync de ambiente e ficam fora do
/// versionamento. A copia versionada foi o que reverteu a `git-branch-setup`: a alteracao
/// entrou no canon, uma copia antiga continuou rastreada e um merge posterior devolveu a
/// versao velha por cima, sem conflito e sem aviso.
/// </summary>
public class SkillMirrorRuleTests
{
  [Theory]
  [InlineData(".claude/skills/git-branch-setup/SKILL.md")]
  [InlineData(".github/skills/workflow-basic/SKILL.md")]
  [InlineData(".agents/skills/jira-connector/SKILL.md")]
  [InlineData(".codex/skills/jira-connector/SKILL.md")]
  [InlineData(".gemini/skills/linear-connector/SKILL.md")]
  public void Evaluate_SkillInsideHarnessMirror_Blocks(string path)
  {
    var decision = SkillMirrorRule.Evaluate(path);

    Assert.Equal(EHookAction.Block, decision.Action);
  }

  /// <summary>A mensagem tem que levar ate o caminho canonico exato — bloquear sem dizer
  /// para onde ir so troca um erro por uma duvida.</summary>
  [Fact]
  public void Evaluate_Blocking_PointsToTheCanonicalPath()
  {
    var decision = SkillMirrorRule.Evaluate(".github/skills/git-branch-setup/SKILL.md");

    Assert.Contains(".ai/<slug>/skills/git-branch-setup/SKILL.md", decision.Message);
  }

  /// <summary>Caminho absoluto com barra invertida e o formato que o harness manda no
  /// Windows.</summary>
  [Fact]
  public void Evaluate_WindowsAbsolutePath_Blocks()
  {
    var decision = SkillMirrorRule.Evaluate(
      @"C:\Projetos\hr-workflow-ai\.claude\skills\update-project-memory\SKILL.md");

    Assert.Equal(EHookAction.Block, decision.Action);
    Assert.Contains("update-project-memory", decision.Message);
  }

  [Fact]
  public void Evaluate_CanonicalSkill_Allows()
  {
    var decision = SkillMirrorRule.Evaluate(".ai/_shared/skills/git-branch-setup/SKILL.md");

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>Outros arquivos da pasta do harness seguem livres: o guard e sobre skill,
  /// nao sobre a pasta.</summary>
  [Theory]
  [InlineData(".claude/skills/README.md")]
  [InlineData(".claude/settings.json")]
  [InlineData(".github/hooks/preToolUse-guards.json")]
  [InlineData("")]
  public void Evaluate_OtherFiles_Allow(string path)
  {
    var decision = SkillMirrorRule.Evaluate(path);

    Assert.Equal(EHookAction.Allow, decision.Action);
  }

  /// <summary>O template do disco manda na mensagem — o embutido e so fallback.</summary>
  [Fact]
  public void Evaluate_WithCustomTemplate_UsesIt()
  {
    var decision = SkillMirrorRule.Evaluate(
      ".claude/skills/minha-skill/SKILL.md", "pare: {{SKILL}} em {{MIRROR}}");

    Assert.Equal("pare: minha-skill em .claude/skills", decision.Message);
  }
}
