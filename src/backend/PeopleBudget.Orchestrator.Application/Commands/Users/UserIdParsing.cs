using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Helpers para converter listas de ids (string) vindas dos requests
/// em value objects, ignorando entradas invalidas/vazias.</summary>
internal static class UserIdParsing
{
  public static List<RoleId> Roles(IReadOnlyList<string>? ids)
    => ids is null
      ? new List<RoleId>()
      : ids.Where(s => Guid.TryParse(s, out _)).Select(RoleId.FromString).Distinct().ToList();

  public static List<SquadId> Squads(IReadOnlyList<string>? ids)
    => ids is null
      ? new List<SquadId>()
      : ids.Where(s => Guid.TryParse(s, out _)).Select(SquadId.FromString).Distinct().ToList();
}
