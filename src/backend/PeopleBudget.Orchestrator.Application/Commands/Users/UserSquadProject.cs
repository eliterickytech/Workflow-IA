using PeopleBudget.Orchestrator.Domain.Aggregates.Squad;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>
/// Deriva o projeto do vinculo (<c>UserProjectMembership</c>) a partir das equipes escolhidas no
/// cadastro de usuario. O vinculo pertence a um projeto e as equipes tambem: quem decide o projeto
/// e a equipe, nunca o projeto ativo da sessao de quem cadastra.
///
/// <para>Equipe global (<c>projectId</c> nulo) serve a qualquer projeto e nao vota. Equipes de
/// projetos diferentes no mesmo vinculo sao recusadas.</para>
/// </summary>
internal static class UserSquadProject
{
  /// <summary>Mensagem quando as equipes escolhidas sao de projetos distintos.</summary>
  public const string MixedProjectsMessage = "As equipes selecionadas pertencem a projetos diferentes.";

  /// <summary>
  /// Valida as equipes escolhidas e devolve o projeto comum a elas, ou <c>null</c> quando todas
  /// sao globais.
  /// </summary>
  /// <param name="ids">Equipes escolhidas.</param>
  /// <param name="catalog">Catalogo de equipes (ativas e inativas).</param>
  /// <param name="alreadyAssigned">Equipes que o vinculo ja tinha: continuam aceitas mesmo inativas.</param>
  public static ProjectId? Resolve(
    IReadOnlyCollection<SquadId> ids,
    IReadOnlyDictionary<Guid, Squad> catalog,
    IReadOnlyCollection<SquadId>? alreadyAssigned = null)
  {
    var projects = new HashSet<ProjectId>();
    foreach (var id in ids)
    {
      if (!catalog.TryGetValue(id.Value, out var squad))
        throw new DomainException($"A equipe '{id.Value}' nao existe.");
      if (!squad.IsActive && alreadyAssigned?.Contains(id) != true)
        throw new DomainException($"A equipe '{squad.Name}' esta inativa.");
      if (squad.ProjectId is not null)
        projects.Add(squad.ProjectId);
    }

    if (projects.Count > 1)
      throw new DomainException(MixedProjectsMessage);
    return projects.Count == 1 ? projects.First() : null;
  }
}
