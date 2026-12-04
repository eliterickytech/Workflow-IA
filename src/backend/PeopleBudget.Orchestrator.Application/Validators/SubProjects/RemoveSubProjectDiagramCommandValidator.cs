using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class RemoveSubProjectDiagramCommandValidator : AbstractValidator<RemoveSubProjectDiagramCommand>
{
  public RemoveSubProjectDiagramCommandValidator()
  {
    RuleFor(x => x.SubProjectId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid SubProject ID format.");
    RuleFor(x => x.DiagramId).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Diagram ID format.");
  }
}
