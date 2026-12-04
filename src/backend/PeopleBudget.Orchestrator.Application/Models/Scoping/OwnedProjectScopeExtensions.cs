namespace PeopleBudget.Orchestrator.Application.Models.Scoping;

/// <summary>
/// Escopo ESTRITO por projeto, para conteudo que sempre tem dono (memorias de execucao,
/// padroes de solucao, playbooks). Diferente de <see cref="ProjectScopeExtensions.ApplyScope{T}"/>,
/// aqui nao existe "compartilhado": item sem projeto so aparece no escopo sem corte
/// (Administrador Global sem projeto pedido). Conhecimento de um produto nao vaza para outro.
/// </summary>
public static class OwnedProjectScopeExtensions
{
  /// <summary>True quando o item do projeto informado esta visivel no escopo.</summary>
  /// <param name="scope">Escopo efetivo.</param>
  /// <param name="projectId">Projeto dono do item; nulo = sem dono conhecido.</param>
  public static bool AllowsOwned(this ProjectScope scope, Guid? projectId)
    => scope.AllProjects || (projectId is Guid id && scope.Allows(id));

  /// <summary>Projetos para filtrar no banco; nulo quando o escopo nao tem corte.</summary>
  /// <param name="scope">Escopo efetivo.</param>
  public static IReadOnlyCollection<Guid>? ProjectFilter(this ProjectScope scope)
    => scope.AllProjects ? null : scope.ProjectIds;
}
