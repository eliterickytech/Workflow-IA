using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

public class IdentitiesTests
{
  [Fact]
  public void CreateNew_ProducesUniqueValues()
  {
    Assert.NotEqual(AgentId.CreateNew(), AgentId.CreateNew());
    Assert.NotEqual(WorkflowId.CreateNew().Value, WorkflowId.CreateNew().Value);
  }

  [Fact]
  public void FromString_RoundTripsGuid()
  {
    var guid = Guid.NewGuid();

    Assert.Equal(guid, AgentId.FromString(guid.ToString()).Value);
    Assert.Equal(guid, ProjectId.FromString(guid.ToString()).Value);
    Assert.Equal(guid, UserId.FromString(guid.ToString()).Value);
  }

  [Fact]
  public void FromString_WithInvalidGuid_Throws()
  {
    Assert.Throws<FormatException>(() => AgentId.FromString("not-a-guid"));
  }

  [Fact]
  public void SameValue_AreEqual()
  {
    var guid = Guid.NewGuid();

    Assert.Equal(new AgentId(guid), new AgentId(guid));
  }

  // Exercita CreateNew de todos os identificadores para garantir cobertura
  // e ausencia de colisao entre tipos.
  [Fact]
  public void AllIdentities_CreateNew_AreNonEmpty()
  {
    var ids = new Guid[]
    {
      AgentId.CreateNew().Value, WorkflowId.CreateNew().Value, UserId.CreateNew().Value,
      SquadId.CreateNew().Value, AgentToolId.CreateNew().Value, UserProjectWorkspaceId.CreateNew().Value,
      AuditLogId.CreateNew().Value, ActivityId.CreateNew().Value, SkillId.CreateNew().Value,
      AgentInstructionId.CreateNew().Value, AgentSkillId.CreateNew().Value, AiProviderId.CreateNew().Value,
      AiModelId.CreateNew().Value, McpServerId.CreateNew().Value, PromptTemplateId.CreateNew().Value,
      McpToolId.CreateNew().Value, WorkflowStepId.CreateNew().Value, ProjectId.CreateNew().Value,
      SubProjectId.CreateNew().Value, TechnologyId.CreateNew().Value, RoleId.CreateNew().Value,
      SubProjectInstructionId.CreateNew().Value, SubProjectDiagramId.CreateNew().Value,
      DomainId.CreateNew().Value, DomainUrlId.CreateNew().Value
    };

    Assert.DoesNotContain(Guid.Empty, ids);
    Assert.Equal(ids.Length, ids.Distinct().Count());
  }

  [Fact]
  public void FromString_IsAvailableForKeyIdentifiers()
  {
    var g = Guid.NewGuid().ToString();

    Assert.Equal(g, SkillId.FromString(g).Value.ToString());
    Assert.Equal(g, McpServerId.FromString(g).Value.ToString());
    Assert.Equal(g, TechnologyId.FromString(g).Value.ToString());
    Assert.Equal(g, RoleId.FromString(g).Value.ToString());
    Assert.Equal(g, DomainId.FromString(g).Value.ToString());
  }
}
