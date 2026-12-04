using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;

namespace PeopleBudget.Orchestrator.Application.Validators.SubProjects;

public class CreateSubProjectCommandValidator : AbstractValidator<CreateSubProjectCommand>
{
  public CreateSubProjectCommandValidator()
  {
    RuleFor(x => x.Request.Name)
      .NotEmpty().WithMessage("Nome do sub-projeto é obrigatório.")
      .MaximumLength(200).WithMessage("Nome deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.Description)
      .NotEmpty().WithMessage("Descrição é obrigatória.")
      .MaximumLength(2000).WithMessage("Descrição deve ter no máximo 2000 caracteres.");

    RuleFor(x => x.Request.ProjectId)
      .NotEmpty().WithMessage("ProjectId é obrigatório.")
      .Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Project ID format.");
  }
}
