using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class UpdateSubProjectCommandValidator : AbstractValidator<UpdateSubProjectCommand>
{
  public UpdateSubProjectCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Description).NotEmpty().MaximumLength(2000);
  }
}
