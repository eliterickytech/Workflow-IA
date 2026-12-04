using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Skills;

namespace PeopleBudget.Orchestrator.Application.Validators.Skills;

public class CreateSkillCommandValidator : AbstractValidator<CreateSkillCommand>
{
  public CreateSkillCommandValidator()
  {
    RuleFor(x => x.Request.Name)
      .NotEmpty().WithMessage("Nome da skill é obrigatório.")
      .MaximumLength(200).WithMessage("Nome deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.Description)
      .NotEmpty().WithMessage("Descrição é obrigatória.");

    RuleFor(x => x.Request.Category)
      .IsInEnum().WithMessage("Categoria inválida.");

    RuleForEach(x => x.Request.Parameters)
      .ChildRules(param =>
      {
        param.RuleFor(p => p.Name)
          .NotEmpty().WithMessage("Nome do parâmetro é obrigatório.");
        param.RuleFor(p => p.Type)
          .NotEmpty().WithMessage("Tipo do parâmetro é obrigatório.");
      });
  }
}
