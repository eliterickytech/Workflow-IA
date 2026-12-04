using PeopleBudget.Orchestrator.Application.Commands.Skills;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Skills;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

public class SkillValidatorsTests
{
  // ── CreateSkillCommandValidator ───────────────────────────────────────────

  private static CreateSkillRequest ValidRequest(List<CreateSkillParameterRequest>? parameters = null)
    => new("Buscar TDN", null, "Consulta a base TDN.", ESkillCategory.Knowledge, null, parameters);

  private static CreateSkillCommand ValidCreate(List<CreateSkillParameterRequest>? parameters = null)
    => new(ValidRequest(parameters), Guid.NewGuid());

  [Fact]
  public void CreateSkill_ValidCommand_Passes()
  {
    var validator = new CreateSkillCommandValidator();

    var result = validator.Validate(ValidCreate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateSkill_ValidWithParameters_Passes()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate(new List<CreateSkillParameterRequest> { new("path", "string", true, null, "caminho") });

    var result = validator.Validate(cmd);

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateSkill_EmptyName_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateSkill_NameTooLong_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Name = new string('n', 201) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateSkill_EmptyDescription_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateSkill_InvalidCategory_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Category = (ESkillCategory)999 } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Category"));
  }

  [Fact]
  public void CreateSkill_ParameterEmptyName_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate(new List<CreateSkillParameterRequest> { new("", "string", true, null, null) });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Parameters"));
  }

  [Fact]
  public void CreateSkill_ParameterEmptyType_Fails()
  {
    var validator = new CreateSkillCommandValidator();
    var cmd = ValidCreate(new List<CreateSkillParameterRequest> { new("path", "", true, null, null) });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Parameters"));
  }

  // ── UpdateSkillCommandValidator ───────────────────────────────────────────

  private static UpdateSkillCommand ValidUpdate()
    => new(Guid.NewGuid().ToString(), new UpdateSkillRequest("Buscar TDN", null, "Consulta a base TDN.", ESkillCategory.Knowledge, null));

  [Fact]
  public void UpdateSkill_ValidCommand_Passes()
  {
    var validator = new UpdateSkillCommandValidator();

    var result = validator.Validate(ValidUpdate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void UpdateSkill_NonGuidId_Fails()
  {
    var validator = new UpdateSkillCommandValidator();
    var cmd = ValidUpdate() with { Id = "nope" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Id"));
  }

  [Fact]
  public void UpdateSkill_EmptyName_Fails()
  {
    var validator = new UpdateSkillCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void UpdateSkill_EmptyDescription_Fails()
  {
    var validator = new UpdateSkillCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void UpdateSkill_InvalidCategory_Fails()
  {
    var validator = new UpdateSkillCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Category = (ESkillCategory)999 } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Category"));
  }
}
