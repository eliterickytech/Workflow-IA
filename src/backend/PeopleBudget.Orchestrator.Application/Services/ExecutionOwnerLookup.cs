using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>Quem disparou a execucao e a(s) squad(s) dessa pessoa no projeto da execucao.</summary>
public sealed record ExecutionOwnerInfo(string? UserId, string? Name, string? Squad);

/// <summary>
/// Resolve o dono das execucoes (nome + squad) para as listagens do Painel Workflow.
///
/// <para>A execucao guarda so o <c>OwnerUserId</c>/<c>OwnerEmail</c>; nome e squad vivem no
/// vinculo da pessoa com o projeto (<c>UserProjectMembership</c>). A squad e a do vinculo do
/// PROJETO DA EXECUCAO — a mesma pessoa pode estar em squads diferentes em cada projeto.
/// Pessoas e squads repetidas sao buscadas uma vez so por chamada.</para>
/// </summary>
public static class ExecutionOwnerLookup
{
  public static async Task<IReadOnlyDictionary<Guid, ExecutionOwnerInfo>> ResolveAsync(
    IEnumerable<WorkflowExecution> executions,
    IUserRepository users,
    ISquadRepository squads,
    CancellationToken ct)
  {
    var userCache = new Dictionary<Guid, UserAggregate?>();
    var squadCache = new Dictionary<Guid, string?>();
    var result = new Dictionary<Guid, ExecutionOwnerInfo>();

    foreach (var execution in executions)
    {
      if (result.ContainsKey(execution.Id)) continue;

      UserAggregate? user = null;
      if (Guid.TryParse(execution.OwnerUserId, out var ownerId))
      {
        if (!userCache.TryGetValue(ownerId, out user))
        {
          user = await users.GetByIdAsync(new UserId(ownerId), ct);
          userCache[ownerId] = user;
        }
      }

      var membership = user?.MembershipForProjectOrFirst(execution.ProjectId?.ToString());
      var name = FirstNonBlank(
        membership?.DisplayName,
        user?.PrimaryDisplayName,
        execution.OwnerEmail,
        membership?.Email);

      string? squad = null;
      if (membership is not null && membership.SquadIds.Count > 0)
      {
        var names = new List<string>();
        foreach (var squadId in membership.SquadIds)
        {
          if (!squadCache.TryGetValue(squadId.Value, out var squadName))
          {
            var found = await squads.GetByIdAsync(squadId, ct);
            squadName = found?.Name;
            squadCache[squadId.Value] = squadName;
          }
          if (!string.IsNullOrWhiteSpace(squadName)) names.Add(squadName);
        }
        squad = names.Count > 0 ? string.Join(", ", names.Distinct(StringComparer.OrdinalIgnoreCase)) : null;
      }

      result[execution.Id] = new ExecutionOwnerInfo(execution.OwnerUserId, name, squad);
    }

    return result;
  }

  private static string? FirstNonBlank(params string?[] values)
    => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
