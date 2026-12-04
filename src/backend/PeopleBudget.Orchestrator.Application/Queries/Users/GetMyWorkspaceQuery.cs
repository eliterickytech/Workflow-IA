using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>
/// Workspace do usuario no projeto ativo (RIC-219): o caminho FISICO, NESTA maquina, do
/// repositorio que centraliza a IA do projeto.
///
/// Existe para que uma ferramenta local possa materializar esse caminho em
/// <c>~/.peoplebudget/</c> e, dali em diante, resolver a raiz do repositorio sem
/// rede — e a peca que falta para o guardrail nao depender de token nem de API no ar.
/// Junta duas fontes que hoje so o cliente conseguiria cruzar: qual subprojeto vale como
/// raiz de IA (catalogo + marcacao pessoal) e onde ele fica NESTA maquina (dado pessoal).
///
/// <para>Quem manda e o subprojeto marcado como centralizador de IA (RIC-235): e o unico
/// que garantidamente tem <c>.ai/</c> e <c>data/</c>, que e o que o consumidor precisa.
/// O subprojeto PADRAO do catalogo (RIC-218) e apenas o fallback, porque "padrao do projeto"
/// responde outra pergunta — em que repositorio se costuma trabalhar — e pode apontar para um
/// subdiretorio de codigo sem <c>.ai/</c>, caso em que a materializacao falharia.</para>
/// </summary>
public record GetMyWorkspaceQuery : IRequest<MyWorkspaceDto>;

public class GetMyWorkspaceQueryHandler : IRequestHandler<GetMyWorkspaceQuery, MyWorkspaceDto>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly IProjectRepository _projects;

  public GetMyWorkspaceQueryHandler(
    ICurrentUserService currentUser,
    IUserRepository users,
    IProjectRepository projects)
  {
    _currentUser = currentUser;
    _users = users;
    _projects = projects;
  }

  public async Task<MyWorkspaceDto> Handle(GetMyWorkspaceQuery query, CancellationToken ct)
  {
    var userId = _currentUser.UserId
      ?? throw new DomainException("Token sem identificador de usuario.");
    var projectId = _currentUser.ActiveProjectId
      ?? throw new DomainException("Token sem projeto ativo.");

    var project = await _projects.GetByIdAsync(new ProjectId(projectId), ct)
      ?? throw new DomainException("Projeto ativo nao encontrado.");

    var user = await _users.GetByIdAsync(new UserId(userId), ct)
      ?? throw new DomainException("Usuario nao encontrado.");

    var membership = user.Projects.FirstOrDefault(m => m.ProjectId.Value == projectId);

    return ResolveAiHub(project, membership)
      ?? ResolveCatalogDefault(project, membership);
  }

  /// <summary>
  /// O subprojeto que o usuario marcou como centralizador de IA nesta maquina, se houver.
  /// Retorna null quando ninguem foi marcado — nao adivinha, deixa o fallback decidir.
  ///
  /// <para>O nome vem do catalogo quando o subprojeto ainda existe la; quando o vinculo
  /// aponta para um subprojeto removido, o caminho continua valendo (o disco nao mudou) e o
  /// nome cai para um rotulo generico, porque perder o caminho por causa de um rename de
  /// catalogo seria pior do que exibir um nome menos preciso.</para>
  /// </summary>
  private static MyWorkspaceDto? ResolveAiHub(Project project, UserProjectMembership? membership)
  {
    var hub = membership?.SubProjectPaths
      .FirstOrDefault(p => p.IsActive && p.IsDefaultForAI && !string.IsNullOrWhiteSpace(p.Path));

    if (hub is null) return null;

    var catalogEntry = hub.SubProjectId is { } subProjectId
      ? project.SubProjects.FirstOrDefault(sub => sub.Id.Value == subProjectId.Value)
      : null;

    return new MyWorkspaceDto(
      project.Id.Value.ToString(),
      project.Name,
      catalogEntry?.Id.Value.ToString() ?? string.Empty,
      catalogEntry?.Name ?? "(centralizador de IA)",
      hub.Path);
  }

  /// <summary>
  /// Fallback para quem ainda nao marcou o centralizador: o subprojeto PADRAO do catalogo
  /// cruzado com o caminho pessoal. <c>Path</c> null quando o caminho nao foi cadastrado —
  /// quem consome trata como "nao materializavel", nao como erro.
  /// </summary>
  private static MyWorkspaceDto ResolveCatalogDefault(
    Project project, UserProjectMembership? membership)
  {
    var defaultSub = project.DefaultSubProject
      ?? throw new DomainException(
        $"O projeto '{project.Name}' nao tem subprojeto padrao definido nem um centralizador "
        + "de IA marcado. Marque um na tela de subprojetos ou em Configuracao pessoal.");

    var path = membership?.SubProjectPaths
      .FirstOrDefault(p => p.IsActive && p.SubProjectId?.Value == defaultSub.Id.Value)?
      .Path;

    return new MyWorkspaceDto(
      project.Id.Value.ToString(),
      project.Name,
      defaultSub.Id.Value.ToString(),
      defaultSub.Name,
      path);
  }
}
