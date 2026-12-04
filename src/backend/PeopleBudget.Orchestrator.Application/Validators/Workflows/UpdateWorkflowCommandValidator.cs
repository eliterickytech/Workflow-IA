using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Workflows;

namespace PeopleBudget.Orchestrator.Application.Validators.Workflows;

public class UpdateWorkflowCommandValidator : AbstractValidator<UpdateWorkflowCommand>
{
  public UpdateWorkflowCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Workflow ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Description).NotEmpty();
  }
}
