using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Projects;

namespace PeopleBudget.Orchestrator.Application.Validators.Projects;

public class CreateProjectCommandValidator : AbstractValidator<CreateProjectCommand>
{
  public CreateProjectCommandValidator()
  {
    RuleFor(x => x.Request.Name)
      .NotEmpty().WithMessage("Nome do projeto é obrigatório.")
      .MaximumLength(200).WithMessage("Nome deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.Slug)
      .NotEmpty().WithMessage("Slug é obrigatório.")
      .MaximumLength(100).WithMessage("Slug deve ter no máximo 100 caracteres.")
      .Matches("^[a-z0-9-]+$").WithMessage("Slug deve conter apenas letras minúsculas, números e hífens.");

    RuleFor(x => x.Request.Description)
      .NotEmpty().WithMessage("Descrição é obrigatória.")
      .MaximumLength(2000).WithMessage("Descrição deve ter no máximo 2000 caracteres.");
  }
}
