using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, UserDto>
{
  private readonly IUserRepository _repository;
  private readonly IRoleRepository _roleRepository;
  private readonly ISquadRepository _squadRepository;
  private readonly IProjectRepository _projectRepository;

  public CreateUserCommandHandler(
    IUserRepository repository,
    IRoleRepository roleRepository,
    ISquadRepository squadRepository,
    IProjectRepository projectRepository)
  {
    _repository = repository;
    _roleRepository = roleRepository;
    _squadRepository = squadRepository;
    _projectRepository = projectRepository;
  }

  /// <summary>
  /// Cria o vinculo da pessoa no projeto das equipes escolhidas. Sem equipe de projeto (todas
  /// globais), vale o projeto da sessao, como antes. Se o e-mail ja existe com vinculo em OUTRO
  /// projeto, a mesma pessoa ganha o vinculo novo (multi-projeto, como na aprovacao de acesso);
  /// se ja tem vinculo no projeto das equipes, o e-mail e duplicado.
  /// </summary>
  public async Task<UserDto> Handle(CreateUserCommand command, CancellationToken ct)
  {
    var req = command.Request;

    var squads = UserIdParsing.Squads(req.SquadIds).ToList();
    if (squads.Count == 0)
      throw new DomainException(
        "Toda pessoa deve pertencer a pelo menos uma squad (RIC-183). Selecione a equipe do usuario.");

    var squadMap = (await _squadRepository.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);
    var squadProject = UserSquadProject.Resolve(squads, squadMap);

    var project = squadProject is not null
      ? await _projectRepository.GetByIdAsync(squadProject, ct)
        ?? throw new DomainException($"O projeto '{squadProject.Value}' da equipe escolhida nao existe.")
      : await SessionProjectAsync(command.ProjectId, ct);

    var existing = await _repository.GetByEmailAsync(req.Email, ct);
    if (existing?.MembershipByProject(project.Id) is not null)
      throw new DuplicateEmailException(req.Email);

    var membership = UserProjectMembership.Create(
      project.Id, req.Email,
      existing?.Projects.Select(m => m.PasswordHash).FirstOrDefault(h => !string.IsNullOrEmpty(h)),
      null, req.DisplayName,
      UserIdParsing.Roles(req.RoleIds), squads,
      isPendingRelease: true);

    User user;
    if (existing is null)
    {
      user = User.CreateWithMembership(membership);
      await _repository.AddAsync(user, ct);
    }
    else
    {
      user = existing;
      user.AddMembership(membership);
      await _repository.UpdateAsync(user, ct);
    }

    var roleMap = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    return membership.ToDto(user.Id.Value, membership.RoleRefs(roleMap), membership.SquadRefs(squadMap));
  }

  /// <summary>Projeto da sessao, ou o primeiro ativo: so vale quando as equipes sao todas globais.</summary>
  private async Task<Domain.Aggregates.Project.Project> SessionProjectAsync(string? projectId, CancellationToken ct)
  {
    if (!string.IsNullOrWhiteSpace(projectId) && Guid.TryParse(projectId, out var pg)
        && await _projectRepository.GetByIdAsync(new ProjectId(pg), ct) is { } session)
      return session;
    var projects = await _projectRepository.GetAllAsync(ct);
    return projects.FirstOrDefault(p => p.IsActive) ?? projects.FirstOrDefault()
      ?? throw new DomainException("Nenhum projeto cadastrado para vincular o usuario.");
  }
}
