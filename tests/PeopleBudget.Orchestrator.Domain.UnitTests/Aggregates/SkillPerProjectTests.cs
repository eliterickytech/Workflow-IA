using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>
/// Skills por projeto (RIC-281): o projeto declara tracker e repositorio, a skill carrega anexos
/// e sabe se pertence a um projeto ou ao catalogo compartilhado, e o caminho em disco e uma
/// funcao so.
/// </summary>
public class SkillPerProjectTests
{
  private static readonly Guid Actor = Guid.NewGuid();

  [Fact]
  public void Project_SetCapabilities_GravaERetornaFalseQuandoIgual()
  {
    var project = ProjectAggregate.Create("P", "p", "d", Actor);

    Assert.True(project.SetCapabilities(ETrackerProvider.Jira, ERepositoryProvider.AzureDevOps, Actor));
    Assert.Equal(ETrackerProvider.Jira, project.Tracker);
    Assert.Equal(ERepositoryProvider.AzureDevOps, project.Repository);
    Assert.False(project.SetCapabilities(ETrackerProvider.Jira, ERepositoryProvider.AzureDevOps, Actor));
    Assert.True(project.SetCapabilities(null, null, Actor));
    Assert.Null(project.Tracker);
  }

  [Fact]
  public void Skill_BelongsToOrShared_CompartilhadaValeParaTodos_PropriaSoParaODono()
  {
    var owner = Guid.NewGuid();
    var shared = SkillAggregate.Create("jira-connector", "d", ESkillCategory.Knowledge, Actor);
    var owned = SkillAggregate.Create("jira-connector", "d", ESkillCategory.Knowledge, Actor);
    owned.AssignProject(owner);

    Assert.True(shared.BelongsToOrShared(owner));
    Assert.True(shared.BelongsToOrShared(Guid.NewGuid()));
    Assert.True(owned.BelongsToOrShared(owner));
    Assert.False(owned.BelongsToOrShared(Guid.NewGuid()));
  }

  [Fact]
  public void Skill_ReplaceAttachments_NormalizaOrdenaEDeduplicaPorCaminho()
  {
    var skill = SkillAggregate.Create("weekly-leader-report", "d", ESkillCategory.Documentation, Actor);

    skill.ReplaceAttachments(
    [
      new SkillAttachment("template.md", "v1"),
      new SkillAttachment(@"references\sonar.md", "s"),
      new SkillAttachment("template.md", "v2"),
    ]);

    Assert.Equal(2, skill.Attachments.Count);
    Assert.Equal("references/sonar.md", skill.Attachments[0].Path);
    Assert.Equal("template.md", skill.Attachments[1].Path);
    Assert.Equal("v2", skill.Attachments[1].Content);
  }

  [Theory]
  [InlineData("")]
  [InlineData("../fora.md")]
  [InlineData("SKILL.md")]
  [InlineData("a//b.md")]
  public void SkillAttachment_RejeitaCaminhoInvalido(string path)
  {
    Assert.Throws<DomainException>(() => new SkillAttachment(path, "x"));
  }

  [Fact]
  public void SkillCatalogPath_MontaOCaminhoPorProjeto()
  {
    Assert.Equal(".ai/workflowai/skills/jira-connector", SkillCatalogPath.Folder("workflowai", "jira-connector"));
    Assert.Equal(".ai/workflowai/skills/jira-connector/SKILL.md", SkillCatalogPath.SkillFile("workflowai", "jira-connector"));
    Assert.Equal(".ai/workflowai/skills/weekly-leader-report/template.md",
      SkillCatalogPath.AttachmentFile("workflowai", "weekly-leader-report", @"\template.md"));
    Assert.Equal(".ai/workflowai/skills", SkillCatalogPath.ProjectFolder(" workflowai "));
    Assert.Throws<ArgumentException>(() => SkillCatalogPath.Folder("", "x"));
  }
}
