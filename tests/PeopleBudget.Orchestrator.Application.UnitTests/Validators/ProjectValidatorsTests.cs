using PeopleBudget.Orchestrator.Application.Commands.Projects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Projects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

public class ProjectValidatorsTests
{
  // ── CreateProjectCommandValidator ─────────────────────────────────────────

  private static CreateProjectCommand ValidCreate()
    => new(new CreateProjectRequest("HR PeopleBudget", "hr-peoplebudget-1", "Orquestrador de agentes."), Guid.NewGuid());

  [Fact]
  public void CreateProject_ValidCommand_Passes()
  {
    var validator = new CreateProjectCommandValidator();

    var result = validator.Validate(ValidCreate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateProject_EmptyName_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateProject_NameTooLong_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Name = new string('n', 201) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateProject_EmptySlug_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Slug = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Slug"));
  }

  [Theory]
  [InlineData("Com Maiuscula")]
  [InlineData("com_underscore")]
  [InlineData("acentuacao-ç")]
  public void CreateProject_InvalidSlugPattern_Fails(string slug)
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Slug = slug } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Slug"));
  }

  [Fact]
  public void CreateProject_SlugTooLong_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Slug = new string('a', 101) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Slug"));
  }

  [Fact]
  public void CreateProject_EmptyDescription_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateProject_DescriptionTooLong_Fails()
  {
    var validator = new CreateProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Description = new string('d', 2001) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  // ── UpdateProjectCommandValidator ─────────────────────────────────────────

  private static UpdateProjectCommand ValidUpdate()
    => new(Guid.NewGuid().ToString(), new UpdateProjectRequest("HR PeopleBudget", "Orquestrador."), Guid.NewGuid());

  [Fact]
  public void UpdateProject_ValidCommand_Passes()
  {
    var validator = new UpdateProjectCommandValidator();

    var result = validator.Validate(ValidUpdate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void UpdateProject_NonGuidId_Fails()
  {
    var validator = new UpdateProjectCommandValidator();
    var cmd = ValidUpdate() with { Id = "xyz" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Id"));
  }

  [Fact]
  public void UpdateProject_EmptyName_Fails()
  {
    var validator = new UpdateProjectCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void UpdateProject_EmptyDescription_Fails()
  {
    var validator = new UpdateProjectCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }
}
