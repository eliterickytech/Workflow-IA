using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>Le a configuracao pessoal (settings) do usuario logado no projeto do
/// token. NUNCA retorna PAT em claro (ver <see cref="UserSettingsMappings"/>).</summary>
public record GetMySettingsQuery(string UserId, string? ProjectId = null) : IRequest<UserSettingsDto>;

public class GetMySettingsQueryHandler : IRequestHandler<GetMySettingsQuery, UserSettingsDto>
{
  private readonly IUserRepository _repository;

  public GetMySettingsQueryHandler(IUserRepository repository)
  {
    _repository = repository;
  }

  public async Task<UserSettingsDto> Handle(GetMySettingsQuery query, CancellationToken ct)
  {
    UserId userId;
    try
    {
      userId = UserId.FromString(query.UserId);
    }
    catch (FormatException)
    {
      throw new UserNotFoundException(query.UserId);
    }

    var user = await _repository.GetByIdAsync(userId, ct)
      ?? throw new UserNotFoundException(query.UserId);

    var membership = user.MembershipForProjectOrFirst(query.ProjectId)
      ?? throw new UserNotFoundException(query.UserId);

    return membership.ToSettingsDto(user.DefaultLlmProviderId?.Value.ToString());
  }
}
