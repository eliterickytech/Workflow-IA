using PeopleBudget.Orchestrator.Application.Commands.SubProjects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.SubProjects;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

public class SubProjectValidatorsTests
{
  // ── CreateSubProjectCommandValidator ──────────────────────────────────────

  private static CreateSubProjectCommand ValidCreate()
    => new(new CreateSubProjectRequest("Worker", null, "Servico de processamento.", Guid.NewGuid().ToString(), null, null), Guid.NewGuid());

  [Fact]
  public void CreateSubProject_ValidCommand_Passes()
  {
    var validator = new CreateSubProjectCommandValidator();

    var result = validator.Validate(ValidCreate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateSubProject_EmptyName_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateSubProject_NameTooLong_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Name = new string('n', 201) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateSubProject_EmptyDescription_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateSubProject_DescriptionTooLong_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { Description = new string('d', 2001) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateSubProject_EmptyProjectId_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { ProjectId = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.ProjectId"));
  }

  [Fact]
  public void CreateSubProject_NonGuidProjectId_Fails()
  {
    var validator = new CreateSubProjectCommandValidator();
    var cmd = ValidCreate() with { Request = ValidCreate().Request with { ProjectId = "nope" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.ProjectId"));
  }

  // ── UpdateSubProjectCommandValidator ──────────────────────────────────────

  private static UpdateSubProjectCommand ValidUpdate()
    => new(Guid.NewGuid().ToString(), new UpdateSubProjectRequest("Worker", null, "Servico de processamento.", null, null), Guid.NewGuid());

  [Fact]
  public void UpdateSubProject_ValidCommand_Passes()
  {
    var validator = new UpdateSubProjectCommandValidator();

    var result = validator.Validate(ValidUpdate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void UpdateSubProject_NonGuidId_Fails()
  {
    var validator = new UpdateSubProjectCommandValidator();
    var cmd = ValidUpdate() with { Id = "bad" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Id"));
  }

  [Fact]
  public void UpdateSubProject_EmptyName_Fails()
  {
    var validator = new UpdateSubProjectCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void UpdateSubProject_EmptyDescription_Fails()
  {
    var validator = new UpdateSubProjectCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void UpdateSubProject_DescriptionTooLong_Fails()
  {
    var validator = new UpdateSubProjectCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Description = new string('d', 2001) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }
}
