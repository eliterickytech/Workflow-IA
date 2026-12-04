using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>Ids das squads do usuario, uniao de todos os memberships. Colecao vazia
/// quando o usuario nao existe ou nao esta em nenhuma squad — pela regra dura da
/// RIC-181, perfil restrito sem squad nao enxerga dado nenhum.</summary>
public record GetUserSquadIdsQuery(Guid UserId) : IRequest<IReadOnlyCollection<Guid>>;

public sealed class GetUserSquadIdsQueryHandler
  : IRequestHandler<GetUserSquadIdsQuery, IReadOnlyCollection<Guid>>
{
  private readonly IUserRepository _users;

  public GetUserSquadIdsQueryHandler(IUserRepository users) => _users = users;

  public async Task<IReadOnlyCollection<Guid>> Handle(
    GetUserSquadIdsQuery request, CancellationToken cancellationToken)
  {
    var user = await _users.GetByIdAsync(new UserId(request.UserId), cancellationToken);
    return user is null
      ? Array.Empty<Guid>()
      : user.Projects.SelectMany(p => p.SquadIds.Select(s => s.Value)).Distinct().ToArray();
  }
}
