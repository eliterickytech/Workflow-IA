using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Workflows;

namespace PeopleBudget.Orchestrator.Application.Validators.Workflows;

public class CreateWorkflowCommandValidator : AbstractValidator<CreateWorkflowCommand>
{
  public CreateWorkflowCommandValidator()
  {
    RuleFor(x => x.Request.Name)
      .NotEmpty().WithMessage("Nome do workflow é obrigatório.")
      .MaximumLength(200).WithMessage("Nome deve ter no máximo 200 caracteres.");

    RuleFor(x => x.Request.Description)
      .NotEmpty().WithMessage("Descrição é obrigatória.");

    RuleFor(x => x.Request.Type)
      .IsInEnum().WithMessage("Tipo de workflow inválido.");

    RuleFor(x => x.Request.Context)
      .IsInEnum().WithMessage("Contexto de workflow inválido.");

    RuleForEach(x => x.Request.Steps)
      .ChildRules(step =>
      {
        step.RuleFor(s => s.AgentId)
          .NotEmpty().WithMessage("AgentId do step é obrigatório.")
          .Must(id => Guid.TryParse(id, out _)).WithMessage("AgentId deve ser um GUID válido.");
        step.RuleFor(s => s.Order)
          .GreaterThan(0).WithMessage("Order deve ser > 0.");
        step.RuleFor(s => s.TimeoutMinutes)
          .GreaterThan(0).WithMessage("Timeout deve ser > 0.");
      });
  }
}
