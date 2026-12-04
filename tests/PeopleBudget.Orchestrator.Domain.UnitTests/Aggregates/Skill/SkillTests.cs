using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Skill;

// Cobertura complementar de Skill: Create+Deactivate ja sao exercitados em
// Specifications/SpecificationTests.cs. Aqui cobrimos AddParameter, ConfigureMCP,
// Update e reforcamos Deactivate.
public class SkillTests
{
  private static SkillAggregate NewSkill()
    => SkillAggregate.Create("git", "controla versao", ESkillCategory.VCS, Guid.NewGuid());

  [Fact]
  public void Create_SetsDefaults()
  {
    var createdBy = Guid.NewGuid();

    // Content substitui o antigo HandlerType (legado, nao executado).
    var sut = SkillAggregate.Create("git", "desc", ESkillCategory.VCS, createdBy, "conteudo md", "Git");

    Assert.Equal("git", sut.Name);
    Assert.Equal("Git", sut.DisplayName);
    Assert.Equal("desc", sut.Description);
    Assert.Equal(ESkillCategory.VCS, sut.Category);
    Assert.Equal("conteudo md", sut.Content);
    Assert.True(sut.IsActive);
    Assert.Equal(createdBy, sut.CreatedBy);
    Assert.NotEqual(default, sut.CreatedAt);
    Assert.Empty(sut.Parameters);
    Assert.Null(sut.MCPServerName);
    Assert.Null(sut.MCPToolName);
  }

  [Fact]
  public void Create_WithoutContentAndDisplayName_LeavesNull()
  {
    var sut = SkillAggregate.Create("git", "desc", ESkillCategory.VCS, Guid.NewGuid());

    Assert.Null(sut.Content);
    Assert.Null(sut.DisplayName);
  }

  [Fact]
  public void AddParameter_AddsParameterWithAllFields()
  {
    var sut = NewSkill();

    sut.AddParameter("path", "string", required: true, defaultValue: "/repo", description: "caminho");

    var parameter = Assert.Single(sut.Parameters);
    Assert.Equal("path", parameter.Name);
    Assert.Equal("string", parameter.Type);
    Assert.True(parameter.Required);
    Assert.Equal("/repo", parameter.DefaultValue);
    Assert.Equal("caminho", parameter.Description);
  }

  [Fact]
  public void AddParameter_WithOptionalDefaults_LeavesNulls()
  {
    var sut = NewSkill();

    sut.AddParameter("flag", "bool", required: false);

    var parameter = Assert.Single(sut.Parameters);
    Assert.Null(parameter.DefaultValue);
    Assert.Null(parameter.Description);
  }

  [Fact]
  public void AddParameter_MultipleTimes_KeepsAll()
  {
    var sut = NewSkill();

    sut.AddParameter("a", "string", true);
    sut.AddParameter("b", "int", false);

    Assert.Equal(2, sut.Parameters.Count);
  }

  [Fact]
  public void ConfigureMCP_SetsServerAndTool()
  {
    var sut = NewSkill();

    sut.ConfigureMCP("figma-server", "get_design_context");

    Assert.Equal("figma-server", sut.MCPServerName);
    Assert.Equal("get_design_context", sut.MCPToolName);
  }

  [Fact]
  public void Update_ReplacesEditableFields()
  {
    var sut = NewSkill();

    // Update(name, displayName?, description, category, content?, isActive).
    // O binding MCP nao e mais tocado pelo Update.
    sut.Update("gitlab", "GitLab", "nova desc", ESkillCategory.DevOps, "novo conteudo", isActive: false);

    Assert.Equal("gitlab", sut.Name);
    Assert.Equal("GitLab", sut.DisplayName);
    Assert.Equal("nova desc", sut.Description);
    Assert.Equal(ESkillCategory.DevOps, sut.Category);
    Assert.Equal("novo conteudo", sut.Content);
    Assert.False(sut.IsActive);
  }

  [Fact]
  public void Update_PreservesMcpBinding()
  {
    var sut = NewSkill();
    sut.ConfigureMCP("srv", "tool");

    sut.Update("git", null, "desc", ESkillCategory.VCS, null, isActive: true);

    // Update nao mexe em MCPServerName/MCPToolName.
    Assert.Equal("srv", sut.MCPServerName);
    Assert.Equal("tool", sut.MCPToolName);
  }

  [Fact]
  public void Deactivate_SetsInactive()
  {
    var sut = NewSkill();

    sut.Deactivate();

    Assert.False(sut.IsActive);
  }
}
