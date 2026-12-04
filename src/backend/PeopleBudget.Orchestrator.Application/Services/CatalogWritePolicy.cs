using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Politica de escrita dos catalogos com escopo por projeto (RIC-191), generalizacao
/// do <see cref="AgentBlockPolicy"/> (RIC-97) para skills, templates, tools, MCP e
/// conteudo de subprojeto: item com ProjectId == null pertence ao catalogo
/// COMPARTILHADO e e read-only para todos exceto o Administrador Global; item com
/// ProjectId so e alterado pelo admin daquele projeto (ou pelo Administrador Global).
/// <see cref="CanEdit"/> alimenta o campo homonimo dos DTOs — o frontend liga/desliga
/// os botoes Editar/Salvar por ele, sem duplicar a regra em TypeScript.
/// </summary>
public static class CatalogWritePolicy
{
  public static bool CanEdit(ICurrentUserService user, Guid? projectId)
  {
    if (user.IsGlobalAdmin)
      return true;
    if (projectId is null)
      return false;
    return user.IsProjectAdmin && user.ActiveProjectId == projectId;
  }

  public static void EnsureCanEdit(ICurrentUserService user, Guid? projectId)
  {
    if (CanEdit(user, projectId))
      return;

    throw projectId is null
      ? new SharedCatalogForbiddenException(
          "Item do catalogo compartilhado e read-only: apenas o Administrador Global pode altera-lo.")
      : new SharedCatalogForbiddenException(
          "Item pertence a outro projeto: apenas o admin daquele projeto (ou o Administrador Global) pode altera-lo.");
  }
}
