using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class SetSubProjectStackKeyCommandValidator : AbstractValidator<SetSubProjectStackKeyCommand>
{
  public SetSubProjectStackKeyCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.Request.StackKey).MaximumLength(200).When(x => x.Request.StackKey is not null);
  }
}
