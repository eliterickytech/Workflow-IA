using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Skill;

/// <summary>RIC-201: aplicabilidade declarada na skill — default universal,
/// normalizacao na substituicao e recusa de expressao invalida.</summary>
public class SkillRequiresTests
{
  private static SkillAggregate NewSkill()
    => SkillAggregate.Create("jira-connector", "Conector", ESkillCategory.DevOps, Guid.NewGuid());

  [Fact]
  public void NewSkill_IsUniversalByDefault()
  {
    Assert.Empty(NewSkill().Requires);
  }

  [Fact]
  public void ReplaceRequires_NormalizesValues()
  {
    var skill = NewSkill();

    skill.ReplaceRequires(new[] { "TRACKER:Jira", "tracker:jira" });

    Assert.Equal(new[] { "tracker:jira" }, skill.Requires);
  }

  [Fact]
  public void ReplaceRequires_WithEmptyList_MakesItUniversal()
  {
    var skill = NewSkill();
    skill.ReplaceRequires(new[] { "tracker:jira" });

    skill.ReplaceRequires(Array.Empty<string>());

    Assert.Empty(skill.Requires);
  }

  [Fact]
  public void ReplaceRequires_WithInvalidExpression_Throws()
  {
    var skill = NewSkill();

    Assert.Throws<DomainException>(() => skill.ReplaceRequires(new[] { "tracker" }));
  }
}
