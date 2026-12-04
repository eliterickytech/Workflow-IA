using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;

/// <summary>Historico de refinamentos da EQUIPE do usuario (mais recentes primeiro),
/// opcionalmente restrito a um projeto. Limite saturado entre 1 e 50.</summary>
public record ListSpecRefinementsQuery(Guid UserId, int Limit, Guid? ProjectId)
  : IRequest<IReadOnlyList<SpecRefinementDto>>;

public sealed class ListSpecRefinementsQueryHandler
  : IRequestHandler<ListSpecRefinementsQuery, IReadOnlyList<SpecRefinementDto>>
{
  private readonly ISpecRefinementRepository _refinements;
  private readonly ICurrentUserService _currentUser;

  public ListSpecRefinementsQueryHandler(
    ISpecRefinementRepository refinements, ICurrentUserService currentUser)
  {
    _refinements = refinements;
    _currentUser = currentUser;
  }

  /// <summary>Com escopo de visao (RIC-235) o historico e o da equipe; sem escopo
  /// — admin global, ou usuario sem squad — permanece o do proprio usuario.</summary>
  public async Task<IReadOnlyList<SpecRefinementDto>> Handle(
    ListSpecRefinementsQuery request, CancellationToken cancellationToken)
  {
    var squadScope = await _currentUser.GetSquadViewScopeAsync(cancellationToken);

    var list = await _refinements.ListByUserAsync(
      request.UserId, Math.Clamp(request.Limit, 1, 50),
      includeInactive: false, projectId: request.ProjectId,
      squadScope: squadScope, ct: cancellationToken);
    return list.Select(s => s.ToDto()).ToList();
  }
}
