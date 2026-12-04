using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Queries.Areas;

/// <summary>Resolve uma Area (Project) ATIVA pelo slug publico. Retorna null
/// quando o slug nao existe OU a area esta inativa — o controller traduz ambos
/// no mesmo 404 generico (anti-enumeracao, RIC-78 RNF-01).</summary>
public record ResolveAreaBySlugQuery(string Slug) : IRequest<AreaContextDto?>;

public class ResolveAreaBySlugQueryHandler
  : IRequestHandler<ResolveAreaBySlugQuery, AreaContextDto?>
{
  private readonly IProjectRepository _projectRepository;

  public ResolveAreaBySlugQueryHandler(IProjectRepository projectRepository)
    => _projectRepository = projectRepository;

  public async Task<AreaContextDto?> Handle(ResolveAreaBySlugQuery query, CancellationToken ct)
  {
    var slug = (query.Slug ?? string.Empty).Trim().ToLowerInvariant();
    if (string.IsNullOrEmpty(slug)) return null;

    var project = await _projectRepository.GetBySlugAsync(slug, ct);
    if (project is null || !project.IsActive) return null;

    return new AreaContextDto(
      project.Id.Value.ToString(),
      project.Name,
      project.Slug,
      project.Description);
  }
}
