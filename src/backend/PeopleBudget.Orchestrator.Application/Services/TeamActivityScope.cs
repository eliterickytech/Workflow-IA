using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// Traduz o escopo de VISAO por equipe (RIC-235) para um conjunto de ids de atividade.
///
/// <para>Existe porque os paineis de metrica agregam <see cref="Domain.Aggregates.Workflow.WorkflowExecution"/>,
/// que nao carrega squad — o vinculo com a equipe passa pelo <c>ActivityId</c>. Sem esta
/// traducao, custo, taxa de sucesso e tempo medio continuariam falando do projeto inteiro
/// ao lado de cards que dizem "sua squad".</para>
///
/// <para>Compartilhado por mais de um handler de dashboard de proposito: dois handlers
/// resolvendo a mesma coisa de jeitos ligeiramente diferentes e como os paineis divergem
/// sem ninguem notar.</para>
/// </summary>
public static class TeamActivityScope
{
  /// <summary>
  /// <c>null</c> quando nao ha corte de visao (admin global, ou usuario sem squad): o
  /// chamador segue com o escopo de projeto, exatamente como antes desta issue. Colecao
  /// vazia quando o usuario tem corte mas nenhuma atividade casa — e o chamador nao deve
  /// confundir os dois casos, porque vazio significa "nada a mostrar" e null significa
  /// "mostre tudo o que o projeto permite".
  /// </summary>
  public static async Task<IReadOnlyCollection<Guid>?> ResolveActivityIdsAsync(
    ICurrentUserService currentUser,
    IActivityRepository activities,
    CancellationToken ct)
  {
    var squadScope = await currentUser.GetSquadViewScopeAsync(ct);
    if (squadScope is null) return null;
    if (squadScope.Count == 0) return Array.Empty<Guid>();

    var projectScope = await currentUser.GetProjectScopeAsync(null, ct);
    var allowedProjects = projectScope.AllProjects
      ? null
      : (IReadOnlyCollection<Guid>)projectScope.ProjectIds;

    return await activities.GetIdsBySquadsAsync(squadScope, allowedProjects, ct);
  }
}
