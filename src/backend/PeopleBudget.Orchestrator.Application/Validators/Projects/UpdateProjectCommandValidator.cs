using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Projects;

namespace PeopleBudget.Orchestrator.Application.Validators.Projects;

public class UpdateProjectCommandValidator : AbstractValidator<UpdateProjectCommand>
{
  public UpdateProjectCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Project ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Description).NotEmpty().MaximumLength(2000);
  }
}
