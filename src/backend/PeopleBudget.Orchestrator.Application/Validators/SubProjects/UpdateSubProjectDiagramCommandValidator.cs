using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class UpdateSubProjectDiagramCommandValidator : AbstractValidator<UpdateSubProjectDiagramCommand>
{
  public UpdateSubProjectDiagramCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.DiagramId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Diagram ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.Content).NotEmpty();
    RuleFor(x => x.Request.Format).NotEmpty().MaximumLength(50);
  }
}
