using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Agents;

namespace PeopleBudget.Orchestrator.Application.Validators.Agents;

public class AddInstructionCommandValidator : AbstractValidator<AddInstructionCommand>
{
  public AddInstructionCommandValidator()
  {
    RuleFor(x => x.AgentId)
      .NotEmpty().WithMessage("AgentId é obrigatório.")
      .Must(id => Guid.TryParse(id, out _)).WithMessage("AgentId deve ser um GUID válido.");

    RuleFor(x => x.Request.Category)
      .NotEmpty().WithMessage("Categoria da instrução é obrigatória.")
      .MaximumLength(100).WithMessage("Categoria deve ter no máximo 100 caracteres.");

    RuleFor(x => x.Request.Content)
      .NotEmpty().WithMessage("Conteúdo da instrução é obrigatório.");

    RuleFor(x => x.Request.Order)
      .GreaterThanOrEqualTo(0).WithMessage("Ordem deve ser >= 0.");
  }
}
