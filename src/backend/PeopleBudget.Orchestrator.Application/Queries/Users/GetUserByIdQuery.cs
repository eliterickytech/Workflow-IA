using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

public record GetUserByIdQuery(string UserId, string? ProjectId = null) : IRequest<UserDto>;

public class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, UserDto>
{
  private readonly IUserRepository _repository;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;

  public GetUserByIdQueryHandler(
    IUserRepository repository,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository)
  {
    _repository = repository;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
  }

  public async Task<UserDto> Handle(GetUserByIdQuery query, CancellationToken ct)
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

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    var squadMap = (await _squadRepository.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);
    var isGlobalAdmin = user.ComputeIsGlobalAdmin(roleMap);
    return membership.ToDto(
      user.Id.Value, membership.RoleRefs(roleMap), membership.SquadRefs(squadMap), isGlobalAdmin,
      defaultLlmProviderId: user.DefaultLlmProviderId?.Value.ToString());
  }
}
