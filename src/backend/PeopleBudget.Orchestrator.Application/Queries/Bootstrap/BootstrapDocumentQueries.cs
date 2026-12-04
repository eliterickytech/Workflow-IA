using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;

namespace PeopleBudget.Orchestrator.Application.Queries.Bootstrap;

/// <summary>Arquivos de bootstrap renderizados de um projeto (versao, hash e texto). Vazio se
/// nenhum foi renderizado.</summary>
public record GetBootstrapDocumentQuery(Guid ProjectId) : IRequest<IReadOnlyList<BootstrapDocumentDto>>;

/// <summary>Texto de um modelo (<c>AGENTS.md</c> ou <c>PROJECT.md</c>): compartilhado
/// (<see cref="ProjectId"/> nulo) ou o efetivo de um projeto.</summary>
public record GetBootstrapTemplateQuery(string TemplateName, Guid? ProjectId) : IRequest<BootstrapTemplateDto?>;

public sealed class BootstrapDocumentQueryHandlers :
  IRequestHandler<GetBootstrapDocumentQuery, IReadOnlyList<BootstrapDocumentDto>>,
  IRequestHandler<GetBootstrapTemplateQuery, BootstrapTemplateDto?>
{
  private readonly IBootstrapDocumentService _service;

  public BootstrapDocumentQueryHandlers(IBootstrapDocumentService service) => _service = service;

  public Task<IReadOnlyList<BootstrapDocumentDto>> Handle(GetBootstrapDocumentQuery query, CancellationToken ct)
    => _service.GetForProjectAsync(query.ProjectId, ct);

  public Task<BootstrapTemplateDto?> Handle(GetBootstrapTemplateQuery query, CancellationToken ct)
    => _service.GetTemplateAsync(query.TemplateName, query.ProjectId, ct);
}
