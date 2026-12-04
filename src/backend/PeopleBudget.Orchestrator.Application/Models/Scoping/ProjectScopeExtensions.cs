using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Application.Models.Scoping;

/// <summary>
/// Filtro central de escopo por projeto (RIC-87). Em vez de reescrever a regra
/// "itens do projeto + compartilhados" em cada handler, a listagem de qualquer
/// <see cref="IProjectScoped"/> aplica <see cref="ApplyScope{T}"/> uma unica vez.
/// </summary>
public static class ProjectScopeExtensions
{
  /// <summary>Mantem os itens do escopo: compartilhados (<c>ProjectId == null</c>)
  /// sempre visiveis + os dos projetos acessiveis. Administrador Global (escopo
  /// <see cref="ProjectScope.All"/>) ve todos.</summary>
  public static IEnumerable<T> ApplyScope<T>(this IEnumerable<T> items, ProjectScope scope)
    where T : IProjectScoped
    => scope.AllProjects
      ? items
      : items.Where(i => i.ProjectId is null || scope.Allows(i.ProjectId.Value));
}
