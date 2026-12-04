using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

/// <summary>RIC-97 (overlay): projecao de runtime ScopeToProject e carimbo de
/// projectId nos blocos novos. Namespace na raiz (...Aggregates) de proposito,
/// ver AgentInstructionTests.</summary>
public class AgentScopeToProjectTests
{
  private static Agent NewAgent()
    => Agent.Create("Ana", "desc", Guid.NewGuid());

  [Fact]
  public void ScopeToProject_RemovesForeignBlocks_KeepsSharedAndOwn()
  {
    var mine = Guid.NewGuid();
    var foreign = Guid.NewGuid();
    var sut = NewAgent();
    sut.AddInstruction("instructions", "shared", 1);
    sut.AddInstruction("instructions", "own", 2, mine);
    sut.AddInstruction("instructions", "foreign", 3, foreign);
    sut.AssignSkill(SkillId.CreateNew());
    sut.AssignSkill(SkillId.CreateNew(), mine);
    sut.AssignSkill(SkillId.CreateNew(), foreign);
    sut.AssignTool(ToolId.CreateNew());
    sut.AssignTool(ToolId.CreateNew(), foreign);

    sut.ScopeToProject(mine);

    Assert.Equal(2, sut.Instructions.Count);
    Assert.DoesNotContain(sut.Instructions, i => i.Content == "foreign");
    Assert.Equal(2, sut.Skills.Count);
    Assert.DoesNotContain(sut.Skills, s => s.ProjectId == foreign);
    Assert.Single(sut.Tools);
    Assert.All(sut.Tools, t => Assert.Null(t.ProjectId));
  }

  [Fact]
  public void ScopeToProject_NullExecutionProject_KeepsOnlyShared()
  {
    var sut = NewAgent();
    sut.AddInstruction("instructions", "shared", 1);
    sut.AddInstruction("instructions", "overlay", 2, Guid.NewGuid());

    sut.ScopeToProject(null);

    var remaining = Assert.Single(sut.Instructions);
    Assert.Equal("shared", remaining.Content);
  }

  [Fact]
  public void ScopeToProject_DoesNotIncrementVersion()
  {
    var sut = NewAgent();
    sut.AddInstruction("instructions", "overlay", 1, Guid.NewGuid());
    var versionBefore = sut.Version.ToString();

    sut.ScopeToProject(Guid.NewGuid());

    Assert.Equal(versionBefore, sut.Version.ToString());
  }

  [Fact]
  public void AddInstruction_StampsProjectId()
  {
    var projectId = Guid.NewGuid();
    var sut = NewAgent();

    sut.AddInstruction("guardrails", "regra do projeto", 1, projectId);
    sut.AddInstruction("guardrails", "regra shared", 2);

    Assert.Equal(projectId, sut.Instructions.First(i => i.Order == 1).ProjectId);
    Assert.Null(sut.Instructions.First(i => i.Order == 2).ProjectId);
  }

  [Fact]
  public void AssignSkillAndTool_StampProjectId()
  {
    var projectId = Guid.NewGuid();
    var sut = NewAgent();

    sut.AssignSkill(SkillId.CreateNew(), projectId);
    var tool = sut.AssignTool(ToolId.CreateNew(), projectId);

    Assert.Equal(projectId, sut.Skills.Single().ProjectId);
    Assert.Equal(projectId, tool.ProjectId);
  }
}
