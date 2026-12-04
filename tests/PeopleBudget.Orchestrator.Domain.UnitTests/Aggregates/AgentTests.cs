using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Events;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates;

public class AgentTests
{
  private static Agent NewAgent()
    => Agent.Create("Ana", "faz codigo", Guid.NewGuid());

  [Fact]
  public void Create_SetsDefaultsAndRaisesEvent()
  {
    var createdBy = Guid.NewGuid();

    var sut = Agent.Create("Ana", "desc", createdBy);

    Assert.Equal("Ana", sut.Name);
    Assert.True(sut.IsActive);
    Assert.Equal(SemanticVersion.Initial, sut.Version);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.Contains(sut.DomainEvents, e => e is AgentCreatedEvent);
  }

  [Fact]
  public void AddInstruction_AddsAndIncrementsVersion()
  {
    var sut = NewAgent();

    sut.AddInstruction("system", "seja util", 1);

    Assert.Single(sut.Instructions);
    Assert.Equal(1, sut.Version.Patch);
    Assert.NotNull(sut.UpdatedAt);
  }

  [Fact]
  public void RemoveInstruction_RemovesExisting()
  {
    var sut = NewAgent();
    sut.AddInstruction("system", "x", 1);
    var id = sut.Instructions.First().Id;

    sut.RemoveInstruction(id);

    Assert.Empty(sut.Instructions);
  }

  [Fact]
  public void RemoveInstruction_WhenMissing_Throws()
  {
    var sut = NewAgent();

    Assert.Throws<InvalidAgentConfigurationException>(
      () => sut.RemoveInstruction(AgentInstructionId.CreateNew()));
  }

  [Fact]
  public void AssignSkill_AddsAndRaisesEvent()
  {
    var sut = NewAgent();
    var skillId = SkillId.CreateNew();

    sut.AssignSkill(skillId);

    Assert.Single(sut.Skills);
    Assert.Contains(sut.DomainEvents, e => e is SkillAssignedToAgentEvent);
  }

  [Fact]
  public void AssignSkill_Duplicate_Throws()
  {
    var sut = NewAgent();
    var skillId = SkillId.CreateNew();
    sut.AssignSkill(skillId);

    Assert.Throws<DuplicateSkillAssignmentException>(() => sut.AssignSkill(skillId));
  }

  [Fact]
  public void RemoveSkill_RemovesExisting()
  {
    var sut = NewAgent();
    sut.AssignSkill(SkillId.CreateNew());
    var agentSkillId = sut.Skills.First().Id;

    sut.RemoveSkill(agentSkillId);

    Assert.Empty(sut.Skills);
  }

  [Fact]
  public void RemoveSkill_WhenMissing_Throws()
  {
    var sut = NewAgent();

    Assert.Throws<InvalidAgentConfigurationException>(
      () => sut.RemoveSkill(AgentSkillId.CreateNew()));
  }

  [Fact]
  public void AssignTool_AddsAndReturnsTool()
  {
    var sut = NewAgent();
    var toolId = ToolId.CreateNew();

    var tool = sut.AssignTool(toolId);

    Assert.Single(sut.Tools);
    Assert.Equal(toolId, tool.ToolId);
  }

  [Fact]
  public void AssignTool_Duplicate_Throws()
  {
    var sut = NewAgent();
    var toolId = ToolId.CreateNew();
    sut.AssignTool(toolId);

    Assert.Throws<DuplicateSkillAssignmentException>(() => sut.AssignTool(toolId));
  }

  [Fact]
  public void RemoveTool_RemovesExisting()
  {
    var sut = NewAgent();
    var tool = sut.AssignTool(ToolId.CreateNew());

    sut.RemoveTool(tool.Id);

    Assert.Empty(sut.Tools);
  }

  [Fact]
  public void RemoveTool_WhenMissing_Throws()
  {
    var sut = NewAgent();

    Assert.Throws<InvalidAgentConfigurationException>(() => sut.RemoveTool(AgentToolId.CreateNew()));
  }

  [Fact]
  public void AddSubAgent_AddsValidChild()
  {
    var sut = NewAgent();
    var child = AgentId.CreateNew();

    sut.AddSubAgent(child);

    Assert.Contains(child, sut.SubAgentIds);
  }

  [Fact]
  public void AddSubAgent_Self_Throws()
  {
    var sut = NewAgent();

    Assert.Throws<InvalidAgentConfigurationException>(() => sut.AddSubAgent(sut.Id));
  }

  [Fact]
  public void AddSubAgent_Duplicate_Throws()
  {
    var sut = NewAgent();
    var child = AgentId.CreateNew();
    sut.AddSubAgent(child);

    Assert.Throws<DuplicateSkillAssignmentException>(() => sut.AddSubAgent(child));
  }

  [Fact]
  public void Deactivate_SetsInactive()
  {
    var sut = NewAgent();

    sut.Deactivate();

    Assert.False(sut.IsActive);
  }

  [Fact]
  public void SetLlmProvider_SetsAllProviderFields()
  {
    var sut = NewAgent();
    var providerId = AiProviderId.CreateNew();
    var modelId = AiModelId.CreateNew();
    var by = Guid.NewGuid();

    sut.SetLlmProvider(providerId, modelId, by);

    Assert.Equal(providerId, sut.LlmProviderId);
    Assert.Equal(modelId, sut.LlmProviderModelId);
    Assert.Equal(by, sut.UpdatedBy);
  }

  [Fact]
  public void Update_ReplacesEditableFields()
  {
    var sut = NewAgent();
    var by = Guid.NewGuid();

    sut.Update("Bia", "nova desc", by);

    Assert.Equal("Bia", sut.Name);
    Assert.Equal("nova desc", sut.Description);
    Assert.Equal(by, sut.UpdatedBy);
  }

  [Fact]
  public void MutationsIncrementVersionCumulatively()
  {
    var sut = NewAgent();

    sut.AddInstruction("a", "b", 1);
    sut.AssignSkill(SkillId.CreateNew());

    Assert.Equal(2, sut.Version.Patch);
  }
}
