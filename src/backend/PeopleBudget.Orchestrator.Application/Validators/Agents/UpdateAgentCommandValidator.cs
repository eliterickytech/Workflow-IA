using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Agents;

namespace PeopleBudget.Orchestrator.Application.Validators.Agents;

public class UpdateAgentCommandValidator : AbstractValidator<UpdateAgentCommand>
{
  public UpdateAgentCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(id => Guid.TryParse(id, out _)).WithMessage("Invalid Agent ID format.");
    RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
    RuleFor(x => x.Request.DisplayName).MaximumLength(200);
    RuleFor(x => x.Request.Description).NotEmpty().MaximumLength(2000);
  }
}
