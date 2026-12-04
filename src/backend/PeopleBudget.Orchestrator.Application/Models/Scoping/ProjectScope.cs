namespace PeopleBudget.Orchestrator.Application.Models.Scoping;

/// <summary>
/// Escopo efetivo de projeto para uma consulta escopavel. <see cref="AllProjects"/>
/// = true significa sem restricao (Administrador Global sem narrowing). Caso
/// contrario, a consulta deve restringir aos <see cref="ProjectIds"/> — conjunto
/// pode ser vazio (<see cref="None"/>), o que significa "nada visivel" e evita
/// vazamento quando um projeto pedido nao pertence ao usuario.
/// </summary>
public sealed class ProjectScope
{
  public bool AllProjects { get; }
  public IReadOnlyCollection<Guid> ProjectIds { get; }

  private ProjectScope(bool allProjects, IReadOnlyCollection<Guid> projectIds)
  {
    AllProjects = allProjects;
    ProjectIds = projectIds;
  }

  /// <summary>Sem restricao de projeto (bypass total — so Administrador Global).</summary>
  public static ProjectScope All { get; } = new(true, Array.Empty<Guid>());

  /// <summary>Nenhum projeto visivel (conjunto vazio — caso de acesso negado).</summary>
  public static ProjectScope None { get; } = new(false, Array.Empty<Guid>());

  public static ProjectScope Of(IEnumerable<Guid> ids)
    => new(false, ids?.Distinct().ToArray() ?? Array.Empty<Guid>());

  public bool IsEmpty => !AllProjects && ProjectIds.Count == 0;

  public bool Allows(Guid projectId) => AllProjects || ProjectIds.Contains(projectId);

  /// <summary>
  /// Resolve o escopo efetivo a partir do perfil + projetos acessiveis + projeto
  /// pedido (narrowing opcional, ex.: query param). Regras:
  /// - Administrador Global: sem projeto pedido => <see cref="All"/>; com projeto
  ///   pedido => apenas ele.
  /// - Demais perfis: base = projetos acessiveis (memberships). Projeto pedido so
  ///   restringe se estiver na base; se estiver fora => <see cref="None"/>
  ///   (nunca amplia — escopo nao burlavel).
  /// </summary>
  public static ProjectScope Resolve(bool isGlobalAdmin, IEnumerable<Guid> accessibleProjectIds, Guid? requestedProjectId)
  {
    if (isGlobalAdmin)
      return requestedProjectId is Guid rg ? Of(new[] { rg }) : All;

    var accessible = accessibleProjectIds?.Distinct().ToArray() ?? Array.Empty<Guid>();
    if (requestedProjectId is Guid req)
      return accessible.Contains(req) ? Of(new[] { req }) : None;

    return Of(accessible);
  }
}
