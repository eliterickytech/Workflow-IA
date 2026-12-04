using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;

/// <summary>Rascunho ativo por (issueKey, mode). Null quando nao ha rascunho.</summary>
public record GetSpecRefinementDraftQuery(string IssueKey, ESpecRefinementMode Mode)
  : IRequest<SpecRefinementDto?>;

public sealed class GetSpecRefinementDraftQueryHandler
  : IRequestHandler<GetSpecRefinementDraftQuery, SpecRefinementDto?>
{
  private readonly ISpecRefinementRepository _refinements;

  public GetSpecRefinementDraftQueryHandler(ISpecRefinementRepository refinements)
    => _refinements = refinements;

  public async Task<SpecRefinementDto?> Handle(GetSpecRefinementDraftQuery request, CancellationToken cancellationToken)
  {
    var spec = await _refinements.GetByIssueAsync(
      request.IssueKey.Trim().ToUpperInvariant(), request.Mode, cancellationToken);
    return spec?.ToDto();
  }
}
