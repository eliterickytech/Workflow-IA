using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>
/// Lista os projetos que a pessoa pode acessar = seus VINCULOS ativos
/// (User.projects[]), com a funcao em cada um. Multitenant: substitui a antiga
/// leitura de `user_projects`.
/// </summary>
public record GetMyProjectsQuery(Guid UserId) : IRequest<IReadOnlyList<UserProjectDto>>;

public class GetMyProjectsQueryHandler
  : IRequestHandler<GetMyProjectsQuery, IReadOnlyList<UserProjectDto>>
{
  private readonly IUserRepository _userRepository;
  private readonly IProjectRepository _projectRepository;
  private readonly IRoleRepository _roleRepository;

  public GetMyProjectsQueryHandler(
    IUserRepository userRepository,
    IProjectRepository projectRepository,
    IRoleRepository roleRepository)
  {
    _userRepository = userRepository;
    _projectRepository = projectRepository;
    _roleRepository = roleRepository;
  }

  public async Task<IReadOnlyList<UserProjectDto>> Handle(
    GetMyProjectsQuery query, CancellationToken ct)
  {
    var user = await _userRepository.GetByIdAsync(new UserId(query.UserId), ct);
    if (user is null || user.Projects.Count == 0) return Array.Empty<UserProjectDto>();

    var projById = (await _projectRepository.GetAllAsync(ct)).ToDictionary(p => p.Id.Value, p => p);
    var roleById = (await _roleRepository.ListAsync(null, ct)).ToDictionary(r => r.Id.Value, r => r.Name);

    var result = new List<UserProjectDto>();
    foreach (var m in user.Projects.Where(p => p.IsActive))
    {
      if (!projById.TryGetValue(m.ProjectId.Value, out var project)) continue;
      var role = m.RoleIds
        .Select(id => roleById.TryGetValue(id.Value, out var n) ? n : null)
        .FirstOrDefault(n => n != null) ?? "Membro";
      result.Add(new UserProjectDto(
        project.Id.Value.ToString(), project.Name, project.Slug, role));
    }
    return result;
  }
}
