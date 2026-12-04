using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Users;

namespace PeopleBudget.Orchestrator.Application.Validators.Users;

public class UpdateMySettingsCommandValidator : AbstractValidator<UpdateMySettingsCommand>
{
  public UpdateMySettingsCommandValidator()
  {
    When(x => x.Request.Tracker is not null, () =>
    {
      RuleFor(x => x.Request.Tracker!.Provider)
        .NotEmpty().WithMessage("Selecione o tracker (JIRA, Azure DevOps ou Linear).");
      RuleFor(x => x.Request.Tracker!.User)
        .NotEmpty().WithMessage("Usuario do tracker e obrigatorio.")
        .MaximumLength(200);
    });

    When(x => x.Request.Repository is not null, () =>
    {
      RuleFor(x => x.Request.Repository!.Provider)
        .NotEmpty().WithMessage("Selecione o repositorio (Bitbucket, GitHub, GitLab ou Azure DevOps).");
      RuleFor(x => x.Request.Repository!.User)
        .NotEmpty().WithMessage("Usuario do repositorio e obrigatorio.")
        .MaximumLength(200);
    });

    RuleForEach(x => x.Request.SubProjectPaths)
      .Must(p => !string.IsNullOrWhiteSpace(p.Path))
      .WithMessage("Cada subprojeto precisa de um caminho.")
      .When(x => x.Request.SubProjectPaths is not null);

    RuleForEach(x => x.Request.McpServers)
      .Must(s => Guid.TryParse(s.McpServerId, out _))
      .WithMessage("Cada credencial MCP precisa de um mcpServerId valido.")
      .When(x => x.Request.McpServers is not null);
  }
}
