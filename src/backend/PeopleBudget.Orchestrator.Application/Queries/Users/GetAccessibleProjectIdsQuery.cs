using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>Ids dos projetos acessiveis ao usuario, derivados dos memberships.
/// Colecao vazia quando o usuario nao existe.</summary>
public record GetAccessibleProjectIdsQuery(Guid UserId) : IRequest<IReadOnlyCollection<Guid>>;

public sealed class GetAccessibleProjectIdsQueryHandler
  : IRequestHandler<GetAccessibleProjectIdsQuery, IReadOnlyCollection<Guid>>
{
  private readonly IUserRepository _users;

  public GetAccessibleProjectIdsQueryHandler(IUserRepository users) => _users = users;

  public async Task<IReadOnlyCollection<Guid>> Handle(
    GetAccessibleProjectIdsQuery request, CancellationToken cancellationToken)
  {
    var user = await _users.GetByIdAsync(new UserId(request.UserId), cancellationToken);
    return user is null
      ? Array.Empty<Guid>()
      : user.Projects.Select(p => p.ProjectId.Value).Distinct().ToArray();
  }
}
