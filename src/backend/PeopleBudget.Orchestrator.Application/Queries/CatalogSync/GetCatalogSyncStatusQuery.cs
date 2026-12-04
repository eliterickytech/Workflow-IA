using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Application.Queries.CatalogSync;

/// <summary>Verificacao somente leitura do sincronizador no escopo (RIC-63/RIC-176) para a
/// abertura do portal.</summary>
public record GetCatalogSyncStatusQuery(CatalogSyncScope Scope) : IRequest<CatalogSyncStatus>;

public class GetCatalogSyncStatusQueryHandler
  : IRequestHandler<GetCatalogSyncStatusQuery, CatalogSyncStatus>
{
  private readonly ICatalogSyncService _service;

  public GetCatalogSyncStatusQueryHandler(ICatalogSyncService service) => _service = service;

  public Task<CatalogSyncStatus> Handle(GetCatalogSyncStatusQuery query, CancellationToken ct)
    => _service.GetStatusAsync(query.Scope, ct);
}
