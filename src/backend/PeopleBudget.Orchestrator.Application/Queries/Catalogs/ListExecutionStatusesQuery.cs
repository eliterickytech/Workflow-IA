using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Catalogs;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Queries.Catalogs;

/// <summary>Retorna os 7 status catalogados ordenados por `order`.
/// Source: collection `execution_statuses` (seedada pela M036).</summary>
public record ListExecutionStatusesQuery() : IRequest<IReadOnlyList<CatalogItemDto>>;

public class ListExecutionStatusesQueryHandler
  : IRequestHandler<ListExecutionStatusesQuery, IReadOnlyList<CatalogItemDto>>
{
  private readonly ICatalogReader _reader;
  public ListExecutionStatusesQueryHandler(ICatalogReader reader) => _reader = reader;

  public Task<IReadOnlyList<CatalogItemDto>> Handle(
    ListExecutionStatusesQuery query, CancellationToken ct)
    => _reader.ListExecutionStatusesAsync(ct);
}
