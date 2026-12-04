using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;

/// <summary>Refinamento por id. Null quando nao existe.</summary>
public record GetSpecRefinementByIdQuery(Guid Id) : IRequest<SpecRefinementDto?>;

public sealed class GetSpecRefinementByIdQueryHandler
  : IRequestHandler<GetSpecRefinementByIdQuery, SpecRefinementDto?>
{
  private readonly ISpecRefinementRepository _refinements;

  public GetSpecRefinementByIdQueryHandler(ISpecRefinementRepository refinements)
    => _refinements = refinements;

  public async Task<SpecRefinementDto?> Handle(GetSpecRefinementByIdQuery request, CancellationToken cancellationToken)
  {
    var spec = await _refinements.GetByIdAsync(request.Id, cancellationToken);
    return spec?.ToDto();
  }
}
