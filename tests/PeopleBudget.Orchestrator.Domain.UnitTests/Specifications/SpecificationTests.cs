using System.Linq.Expressions;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Specifications;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Specifications;

public class SpecificationTests
{
  private sealed class PositiveSpec : Specification<int>
  {
    public override Expression<Func<int, bool>> ToExpression() => n => n > 0;
  }

  private sealed class EvenSpec : Specification<int>
  {
    public override Expression<Func<int, bool>> ToExpression() => n => n % 2 == 0;
  }

  [Fact]
  public void IsSatisfiedBy_EvaluatesExpression()
  {
    var sut = new PositiveSpec();

    Assert.True(sut.IsSatisfiedBy(5));
    Assert.False(sut.IsSatisfiedBy(-1));
  }

  [Theory]
  [InlineData(4, true)]   // positivo e par
  [InlineData(3, false)]  // positivo, impar
  [InlineData(-2, false)] // par, nao positivo
  public void And_RequiresBoth(int value, bool expected)
  {
    var sut = new PositiveSpec().And(new EvenSpec());

    Assert.Equal(expected, sut.IsSatisfiedBy(value));
  }

  [Theory]
  [InlineData(3, true)]   // positivo
  [InlineData(-2, true)]  // par
  [InlineData(-1, false)] // nenhum
  public void Or_RequiresEither(int value, bool expected)
  {
    var sut = new PositiveSpec().Or(new EvenSpec());

    Assert.Equal(expected, sut.IsSatisfiedBy(value));
  }

  [Theory]
  [InlineData(-1, true)]
  [InlineData(5, false)]
  public void Not_InvertsResult(int value, bool expected)
  {
    var sut = new PositiveSpec().Not();

    Assert.Equal(expected, sut.IsSatisfiedBy(value));
  }

  // ---- Agent specifications ----

  private static Agent NewAgent()
    => Agent.Create("Ana", "desc", Guid.NewGuid());

  [Fact]
  public void ActiveAgentSpecification_MatchesActiveOnly()
  {
    var sut = new ActiveAgentSpecification();
    var active = NewAgent();
    var inactive = NewAgent();
    inactive.Deactivate();

    Assert.True(sut.IsSatisfiedBy(active));
    Assert.False(sut.IsSatisfiedBy(inactive));
  }

  // ---- Workflow specifications ----

  private static Workflow NewWorkflow(EWorkflowType type = default, EWorkflowContext context = default)
    => Workflow.Create("wf", "desc", type, context, Guid.NewGuid());

  [Fact]
  public void ActiveWorkflowSpecification_MatchesActiveOnly()
  {
    var sut = new ActiveWorkflowSpecification();
    var inactive = NewWorkflow();
    inactive.Deactivate();

    Assert.True(sut.IsSatisfiedBy(NewWorkflow()));
    Assert.False(sut.IsSatisfiedBy(inactive));
  }

  [Fact]
  public void AllWorkflowsSpecification_MatchesEverything()
  {
    var sut = new AllWorkflowsSpecification();
    var inactive = NewWorkflow();
    inactive.Deactivate();

    Assert.True(sut.IsSatisfiedBy(NewWorkflow()));
    Assert.True(sut.IsSatisfiedBy(inactive));
  }

  [Fact]
  public void WorkflowByTypeAndContextSpecification_MatchesTypeContextAndActive()
  {
    var type = Enum.GetValues<EWorkflowType>()[0];
    var context = Enum.GetValues<EWorkflowContext>()[0];
    var sut = new WorkflowByTypeAndContextSpecification(type, context);

    Assert.True(sut.IsSatisfiedBy(NewWorkflow(type, context)));
  }

  // ---- Skill specifications ----

  private static Skill NewSkill(ESkillCategory category = default)
    => Skill.Create("skill", "desc", category, Guid.NewGuid());

  [Fact]
  public void ActiveSkillSpecification_MatchesActiveOnly()
  {
    var sut = new ActiveSkillSpecification();
    var inactive = NewSkill();
    inactive.Deactivate();

    Assert.True(sut.IsSatisfiedBy(NewSkill()));
    Assert.False(sut.IsSatisfiedBy(inactive));
  }

  [Fact]
  public void SkillByCategorySpecification_MatchesCategoryAndActive()
  {
    var category = Enum.GetValues<ESkillCategory>()[0];
    var sut = new SkillByCategorySpecification(category);

    Assert.True(sut.IsSatisfiedBy(NewSkill(category)));
  }
}
