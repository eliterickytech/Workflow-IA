using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.LlmProviders;

/// <summary>Catalogo de provedores LLM ativos (para os tiles da UI).</summary>
public record ListLlmProvidersQuery(Guid? ProjectId = null) : IRequest<IReadOnlyList<LlmProviderDto>>;

public class ListLlmProvidersQueryHandler
  : IRequestHandler<ListLlmProvidersQuery, IReadOnlyList<LlmProviderDto>>
{
  private readonly IAiProviderRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public ListLlmProvidersQueryHandler(IAiProviderRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<LlmProviderDto>> Handle(ListLlmProvidersQuery query, CancellationToken ct)
  {
    var providers = await _repository.ListActiveAsync(ct);
    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return providers
      .ApplyScope(scope)
      .Select(p => p.ToDto())
      .ToList();
  }
}
