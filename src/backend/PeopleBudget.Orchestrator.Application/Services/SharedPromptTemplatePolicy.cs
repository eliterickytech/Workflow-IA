using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Politica de leitura dos modelos de prompt do catalogo COMPARTILHADO (ProjectId == null,
/// projetados em <c>.ai/_shared/templates</c>): so o Administrador Global os enxerga. Os
/// demais perfis veem apenas os modelos de projeto. A escrita continua na
/// <see cref="CatalogWritePolicy"/>.
/// </summary>
public static class SharedPromptTemplatePolicy
{
  public static bool CanView(ICurrentUserService user, Guid? projectId)
    => projectId is not null || user.IsGlobalAdmin;

  public static void EnsureCanView(ICurrentUserService user, Guid? projectId)
  {
    if (CanView(user, projectId))
      return;

    throw new SharedCatalogForbiddenException(
      "Modelo do catalogo compartilhado: apenas o Administrador Global pode visualiza-lo.");
  }
}
