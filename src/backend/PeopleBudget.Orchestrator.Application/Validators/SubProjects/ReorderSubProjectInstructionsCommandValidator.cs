using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class ReorderSubProjectInstructionsCommandValidator : AbstractValidator<ReorderSubProjectInstructionsCommand>
{
  public ReorderSubProjectInstructionsCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.Request.OrderedIds).NotEmpty();
    RuleForEach(x => x.Request.OrderedIds).Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Instruction ID format.");
  }
}
