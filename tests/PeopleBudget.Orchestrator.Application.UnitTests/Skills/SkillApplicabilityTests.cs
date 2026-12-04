using PeopleBudget.Orchestrator.Application.Services.Skills;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Skills;

/// <summary>
/// A regra unica de visibilidade de skill por projeto (RIC-281): propria ou compartilhada, ativa,
/// e com <c>Requires</c> satisfeito pelo perfil do PROJETO. E o que faz um projeto Jira receber
/// <c>jira-connector</c> e nao <c>linear-connector</c>.
/// </summary>
public class SkillApplicabilityTests
{
  private static readonly Guid Actor = Guid.NewGuid();
  private readonly Guid _jiraProject = Guid.NewGuid();

  private SkillScope JiraScope() => new(
    _jiraProject, "hr-peoplebudget",
    UserCapabilityProfile.FromCapabilities(["project:hr-peoplebudget", "tracker:jira", "repository:azuredevops"]));

  private static Skill Shared(string name, params string[] requires)
  {
    var skill = Skill.Create(name, "d", ESkillCategory.Knowledge, Actor, content: "# " + name);
    skill.ReplaceRequires(requires);
    return skill;
  }

  [Fact]
  public void ProjetoJira_RecebeJiraENaoLinear()
  {
    var jira = Shared("jira-connector", "tracker:jira");
    var linear = Shared("linear-connector", "tracker:linear");

    Assert.True(SkillApplicability.IsVisibleTo(jira, JiraScope()));
    Assert.False(SkillApplicability.IsVisibleTo(linear, JiraScope()));
  }

  [Fact]
  public void SkillUniversal_ValeParaQualquerProjeto()
  {
    Assert.True(SkillApplicability.IsVisibleTo(Shared("git-commit"), JiraScope()));
  }

  [Fact]
  public void SkillPropriaDeOutroProjeto_NaoEntra()
  {
    var other = Shared("so-do-outro");
    other.AssignProject(Guid.NewGuid());

    Assert.False(SkillApplicability.IsVisibleTo(other, JiraScope()));
  }

  [Fact]
  public void SkillPropriaDoProjeto_EntraMesmoComRequires()
  {
    var mine = Shared("so-minha", "tracker:jira");
    mine.AssignProject(_jiraProject);

    Assert.True(SkillApplicability.IsVisibleTo(mine, JiraScope()));
  }

  [Fact]
  public void SkillInativa_NaoEntra()
  {
    var off = Shared("desligada");
    off.Deactivate();

    Assert.False(SkillApplicability.IsVisibleTo(off, JiraScope()));
  }

  /// <summary>Perfil vazio (projeto sem tracker declarado e sem membro configurado) so recebe
  /// skills universais: falha segura, nunca o catalogo inteiro.</summary>
  [Fact]
  public void PerfilVazio_SoUniversais()
  {
    var scope = new SkillScope(_jiraProject, "x", UserCapabilityProfile.Empty);

    Assert.True(SkillApplicability.IsVisibleTo(Shared("git-commit"), scope));
    Assert.False(SkillApplicability.IsVisibleTo(Shared("jira-connector", "tracker:jira"), scope));
  }

  [Fact]
  public void VisibleTo_OrdenaPeloNome()
  {
    var visible = SkillApplicability.VisibleTo(
      [Shared("zeta"), Shared("alfa"), Shared("linear-connector", "tracker:linear")], JiraScope());

    Assert.Equal(["alfa", "zeta"], visible.Select(s => s.Name).ToArray());
  }
}
