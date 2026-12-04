using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

namespace PeopleBudget.Orchestrator.Application.Commands.Bootstrap;

/// <summary>Substitui o texto de um modelo de bootstrap (<c>AGENTS.md</c> ou <c>PROJECT.md</c>,
/// RIC-280): compartilhado quando <see cref="ProjectId"/> e nulo, sobrescrita do projeto quando
/// informado. Texto vazio no projeto remove a sobrescrita.</summary>
public record UpdateBootstrapTemplateCommand(string TemplateName, Guid? ProjectId, string? Template, Guid ActorUserId)
  : IRequest<BootstrapTemplateDto>;

/// <summary>Re-renderiza os arquivos de bootstrap de um projeto sob demanda (botao do Portal). Nao escreve em disco.</summary>
public record RefreshBootstrapDocumentCommand(Guid ProjectId, Guid ActorUserId)
  : IRequest<IReadOnlyList<BootstrapDocumentDto>>;

public sealed class BootstrapDocumentCommandHandlers :
  IRequestHandler<UpdateBootstrapTemplateCommand, BootstrapTemplateDto>,
  IRequestHandler<RefreshBootstrapDocumentCommand, IReadOnlyList<BootstrapDocumentDto>>
{
  private readonly IBootstrapDocumentService _service;

  public BootstrapDocumentCommandHandlers(IBootstrapDocumentService service) => _service = service;

  public Task<BootstrapTemplateDto> Handle(UpdateBootstrapTemplateCommand command, CancellationToken ct)
    => _service.UpdateTemplateAsync(command.TemplateName, command.ProjectId, command.Template, command.ActorUserId, ct);

  public Task<IReadOnlyList<BootstrapDocumentDto>> Handle(RefreshBootstrapDocumentCommand command, CancellationToken ct)
    => _service.RefreshProjectAsync(command.ProjectId, command.ActorUserId, ct);
}
