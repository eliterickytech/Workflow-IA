using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class UpdateSubProjectInstructionCommandValidator : AbstractValidator<UpdateSubProjectInstructionCommand>
{
  public UpdateSubProjectInstructionCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.InstructionId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Instruction ID format.");
    RuleFor(x => x.Request.Category).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Title).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Content).NotEmpty();
  }
}
