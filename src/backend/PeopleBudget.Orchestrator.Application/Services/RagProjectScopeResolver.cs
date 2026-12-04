using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Resolve o projeto da recuperacao antes de consultar qualquer indice.</summary>
public sealed class RagProjectScopeResolver(IProjectRepository projects, IRagUserContext context,
  ICurrentUserService? currentUser = null) : IRagProjectScopeResolver
{
  public async Task<RagProjectScope> ResolveAsync(IReadOnlyCollection<string>? requestedProjects, CancellationToken ct = default)
  {
    var requested = requestedProjects?.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
    var authenticated = currentUser?.IsAuthenticated == true;
    var active = authenticated ? currentUser!.ActiveProjectId : context.ProjectId;
    var allowed = authenticated ? await currentUser!.GetProjectScopeAsync(null, ct) : null;
    var catalog = await projects.GetAllAsync(ct);
    if (requested.Count == 0 && active is Guid activeId) requested.Add(activeId.ToString());
    if (requested.Count == 0)
    {
      if (authenticated && currentUser!.IsGlobalAdmin)
      {
        context.ProjectId = null;
        return new(true, [], []);
      }
      throw new DomainException("Projeto obrigatorio para recuperar conhecimento. Selecione o projeto da atividade.");
    }
    var selected = new List<Domain.Aggregates.Project.Project>();
    foreach (var name in requested)
    {
      var project = catalog.SingleOrDefault(p => p.Slug.Equals(name, StringComparison.OrdinalIgnoreCase) || p.Id.Value.ToString().Equals(name, StringComparison.OrdinalIgnoreCase));
      if (project is null || (allowed is not null && !allowed.Allows(project.Id.Value))
          || (!authenticated && active is Guid owner && owner != project.Id.Value))
        throw new DomainException("Projeto solicitado nao autorizado para a recuperacao de conhecimento.");
      selected.Add(project);
    }
    context.ProjectId = selected.Count == 1 ? selected[0].Id.Value : null;
    return new(false, selected.Select(p => p.Id.Value).ToList(), selected.Select(p => p.Slug).ToList());
  }
}
