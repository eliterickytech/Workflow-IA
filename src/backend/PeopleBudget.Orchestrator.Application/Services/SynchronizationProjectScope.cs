using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Somente o administrador global escolhe projeto fora do vinculo ativo.</summary>
public static class SynchronizationProjectScope
{
  public static async Task<Guid> ResolveAsync(ICurrentUserService user, Guid? requestedProjectId, CancellationToken ct)
  {
    if (!user.IsGlobalAdmin && requestedProjectId is Guid requested && requested != user.ActiveProjectId)
      throw new SharedCatalogForbiddenException("Somente o administrador global pode selecionar outro projeto na sincronizacao.");
    var projectId = requestedProjectId ?? user.ActiveProjectId
      ?? throw new DomainException("Selecione um projeto para sincronizar.");
    if (projectId == Guid.Empty || !(await user.GetProjectScopeAsync(projectId, ct)).Allows(projectId))
      throw new SharedCatalogForbiddenException("Projeto fora do acesso do usuario. Nenhum arquivo foi sincronizado.");
    return projectId;
  }
}
