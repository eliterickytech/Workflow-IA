using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Validators.Workflows;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Validators;

public class WorkflowValidatorsTests
{
  // ── CreateWorkflowCommandValidator ────────────────────────────────────────

  private static CreateWorkflowRequest ValidRequest(List<CreateWorkflowStepRequest>? steps = null)
    => new("SDD Simple", "Fluxo padrao.", EWorkflowType.Simple, EWorkflowContext.Backend, true, true, steps);

  private static CreateWorkflowCommand ValidCreate(List<CreateWorkflowStepRequest>? steps = null)
    => new(ValidRequest(steps), Guid.NewGuid());

  private static CreateWorkflowStepRequest ValidStep()
    => new(Guid.NewGuid().ToString(), "ProductOwner", 1, false, 30);

  [Fact]
  public void CreateWorkflow_ValidCommand_Passes()
  {
    var validator = new CreateWorkflowCommandValidator();

    var result = validator.Validate(ValidCreate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateWorkflow_ValidWithSteps_Passes()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate(new List<CreateWorkflowStepRequest> { ValidStep() });

    var result = validator.Validate(cmd);

    Assert.True(result.IsValid);
  }

  [Fact]
  public void CreateWorkflow_EmptyName_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateWorkflow_NameTooLong_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Name = new string('n', 201) } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void CreateWorkflow_EmptyDescription_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }

  [Fact]
  public void CreateWorkflow_InvalidType_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Type = (EWorkflowType)999 } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Type"));
  }

  [Fact]
  public void CreateWorkflow_InvalidContext_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate() with { Request = ValidRequest() with { Context = (EWorkflowContext)999 } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Context"));
  }

  [Fact]
  public void CreateWorkflow_StepEmptyAgentId_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate(new List<CreateWorkflowStepRequest> { ValidStep() with { AgentId = "" } });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Steps"));
  }

  [Fact]
  public void CreateWorkflow_StepNonGuidAgentId_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate(new List<CreateWorkflowStepRequest> { ValidStep() with { AgentId = "abc" } });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Steps"));
  }

  [Fact]
  public void CreateWorkflow_StepOrderNotPositive_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate(new List<CreateWorkflowStepRequest> { ValidStep() with { Order = 0 } });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Steps"));
  }

  [Fact]
  public void CreateWorkflow_StepTimeoutNotPositive_Fails()
  {
    var validator = new CreateWorkflowCommandValidator();
    var cmd = ValidCreate(new List<CreateWorkflowStepRequest> { ValidStep() with { TimeoutMinutes = 0 } });

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorContaining("Steps"));
  }

  // ── UpdateWorkflowCommandValidator ────────────────────────────────────────

  private static UpdateWorkflowCommand ValidUpdate()
    => new(Guid.NewGuid().ToString(), new UpdateWorkflowRequest("SDD Simple", "Fluxo padrao.", true, true));

  [Fact]
  public void UpdateWorkflow_ValidCommand_Passes()
  {
    var validator = new UpdateWorkflowCommandValidator();

    var result = validator.Validate(ValidUpdate());

    Assert.True(result.IsValid);
  }

  [Fact]
  public void UpdateWorkflow_NonGuidId_Fails()
  {
    var validator = new UpdateWorkflowCommandValidator();
    var cmd = ValidUpdate() with { Id = "bad" };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Id"));
  }

  [Fact]
  public void UpdateWorkflow_EmptyName_Fails()
  {
    var validator = new UpdateWorkflowCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Name = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Name"));
  }

  [Fact]
  public void UpdateWorkflow_EmptyDescription_Fails()
  {
    var validator = new UpdateWorkflowCommandValidator();
    var cmd = ValidUpdate() with { Request = ValidUpdate().Request with { Description = "" } };

    var result = validator.Validate(cmd);

    Assert.False(result.IsValid);
    Assert.True(result.HasErrorFor("Request.Description"));
  }
}
