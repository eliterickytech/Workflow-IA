using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Agents;

namespace PeopleBudget.Orchestrator.Application.Validators.Agents;

public class CreateAgentCommandValidator : AbstractValidator<CreateAgentCommand>
{
  public CreateAgentCommandValidator()
  {
    RuleFor(x => x.Request.Name)
      .NotEmpty().WithMessage("Nome do agente é obrigatório.")
      .MaximumLength(200).WithMessage("Nome deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.DisplayName)
      .MaximumLength(200).WithMessage("Nome de exibição deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.Description)
      .NotEmpty().WithMessage("Descrição é obrigatória.")
      .MaximumLength(2000).WithMessage("Descrição deve ter no máximo 2000 caracteres.");
  }
}
