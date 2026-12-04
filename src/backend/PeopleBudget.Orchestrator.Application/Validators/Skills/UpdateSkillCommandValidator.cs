using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Skills;

namespace PeopleBudget.Orchestrator.Application.Validators.Skills;

public class UpdateSkillCommandValidator : AbstractValidator<UpdateSkillCommand>
{
  public UpdateSkillCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Skill ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Description).NotEmpty();
    RuleFor(x => x.Request.Category).IsInEnum();
  }
}
