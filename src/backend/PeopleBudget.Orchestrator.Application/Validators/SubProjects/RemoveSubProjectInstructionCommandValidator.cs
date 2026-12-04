using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class RemoveSubProjectInstructionCommandValidator : AbstractValidator<RemoveSubProjectInstructionCommand>
{
  public RemoveSubProjectInstructionCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.InstructionId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Instruction ID format.");
  }
}
