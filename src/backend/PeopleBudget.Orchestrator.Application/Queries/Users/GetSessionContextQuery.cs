using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.Users;

/// <summary>
/// Contexto de bootstrap da sessao (RIC-236): quem e a pessoa, onde ela pode trabalhar e
/// o que pode escolher — resolvido do banco em UMA chamada.
///
/// <para>Substitui a lista de produtos hardcoded no <c>AGENTS.md</c> secao 0 e o catalogo
/// de workflows sem recorte. Quem consome e o hook de SessionStart, que roda antes de
/// qualquer coisa e nao tem orcamento para varios round-trips.</para>
///
/// <para>Regra dura: este handler nao inventa nada. Sem projeto ativo na sessao, o
/// <c>ActiveProject</c> vem null e os subprojetos e workflows vem vazios — o agente
/// pergunta em vez de assumir. Nao existe "primeiro projeto da lista" como default
/// silencioso.</para>
/// </summary>
public record GetSessionContextQuery : IRequest<SessionContextDto>;

public sealed class GetSessionContextQueryHandler
  : IRequestHandler<GetSessionContextQuery, SessionContextDto>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;
  private readonly IProjectRepository _projects;
  private readonly IRoleRepository _roles;
  private readonly ISquadRepository _squads;
  private readonly IWorkflowRepository _workflows;
  private readonly IBootstrapDocumentRepository? _bootstrapDocuments;

  public GetSessionContextQueryHandler(
    ICurrentUserService currentUser,
    IUserRepository users,
    IProjectRepository projects,
    IRoleRepository roles,
    ISquadRepository squads,
    IWorkflowRepository workflows,
    IBootstrapDocumentRepository? bootstrapDocuments = null)
  {
    _currentUser = currentUser;
    _users = users;
    _projects = projects;
    _roles = roles;
    _squads = squads;
    _workflows = workflows;
    _bootstrapDocuments = bootstrapDocuments;
  }

  public async Task<SessionContextDto> Handle(GetSessionContextQuery query, CancellationToken ct)
  {
    var userId = _currentUser.UserId
      ?? throw new DomainException("Token sem identificador de usuario.");

    var user = await _users.GetByIdAsync(new UserId(userId), ct)
      ?? throw new DomainException("Usuario do token nao existe mais.");

    var roleMap = (await _roles.ListAsync(null, ct)).ToDictionary(r => r.Id.Value);
    var squadMap = (await _squads.ListAsync(null, ct)).ToDictionary(s => s.Id.Value);
    var projectMap = (await _projects.GetAllAsync(ct)).ToDictionary(p => p.Id.Value);

    var activeProjectId = _currentUser.ActiveProjectId;

    var projects = BuildProjects(user, projectMap, roleMap, activeProjectId);
    var activeProject = projects.FirstOrDefault(p => p.IsActive);

    var membership = activeProjectId is { } active
      ? user.Projects.FirstOrDefault(m => m.ProjectId.Value == active)
      : null;

    var squads = membership is null
      ? Array.Empty<SessionContextSquadDto>()
      : membership.SquadRefs(squadMap)
        .Select(s => new SessionContextSquadDto(s.Id, s.Name, s.Slug))
        .ToArray();

    var subProjects = BuildSubProjects(projectMap, membership, activeProjectId);
    var workflows = await BuildWorkflowsAsync(activeProjectId, ct);
    var bootstrap = await BuildBootstrapAsync(activeProjectId, ct);

    return new SessionContextDto(
      new SessionContextUserDto(
        user.Id.Value.ToString(),
        user.PrimaryEmail,
        user.PrimaryDisplayName,
        user.ComputeIsGlobalAdmin(roleMap)),
      squads,
      projects,
      activeProject,
      subProjects,
      workflows,
      bootstrap);
  }

  /// <summary>
  /// Versao e hash dos arquivos de bootstrap do projeto ativo (RIC-280) — o AGENTS.md da raiz e
  /// o .ai/&lt;slug&gt;/PROJECT.md —, para o hook de sessao comparar com o disco sem baixar o
  /// texto inteiro. Os da raiz vem primeiro, na ordem em que sao lidos. Lista vazia quando o
  /// projeto ainda nao foi renderizado — o hook entao avisa que precisa materializar.
  /// </summary>
  private async Task<IReadOnlyList<SessionContextBootstrapDto>> BuildBootstrapAsync(
    Guid? activeProjectId, CancellationToken ct)
  {
    if (_bootstrapDocuments is null || activeProjectId is not { } projectId)
      return Array.Empty<SessionContextBootstrapDto>();

    var documents = await _bootstrapDocuments.ListByProjectAsync(projectId, ct);
    return documents
      .Where(d => d.IsActive && d.ContentHash is not null)
      .OrderBy(d => d.FileName.Contains('/'))
      .ThenBy(d => d.FileName, StringComparer.Ordinal)
      .Select(d => new SessionContextBootstrapDto(d.FileName, d.Version.ToString(), d.ContentHash))
      .ToArray();
  }

  /// <summary>Projetos com vinculo ATIVO, cada um com a funcao da pessoa ali. Vinculo
  /// apontando para projeto inexistente e ignorado em silencio: e sujeira de dado, nao
  /// escolha valida para oferecer ao usuario.</summary>
  private static IReadOnlyList<SessionContextProjectDto> BuildProjects(
    Domain.Aggregates.User.User user,
    IReadOnlyDictionary<Guid, Domain.Aggregates.Project.Project> projectMap,
    IReadOnlyDictionary<Guid, Domain.Aggregates.Role.Role> roleMap,
    Guid? activeProjectId)
  {
    var result = new List<SessionContextProjectDto>();

    foreach (var membership in user.Projects.Where(m => m.IsActive))
    {
      if (!projectMap.TryGetValue(membership.ProjectId.Value, out var project)) continue;

      var role = membership.RoleIds
        .Select(id => roleMap.TryGetValue(id.Value, out var r) ? r.Name : null)
        .FirstOrDefault(name => name is not null) ?? "Membro";

      result.Add(new SessionContextProjectDto(
        project.Id.Value.ToString(),
        project.Name,
        project.Slug,
        role,
        project.Id.Value == activeProjectId));
    }

    return result;
  }

  /// <summary>
  /// Subprojetos ATIVOS do projeto da sessao, cruzados com os caminhos que a pessoa
  /// cadastrou nesta maquina.
  ///
  /// <para>O cruzamento e o ponto: o catalogo sabe QUAIS repositorios existem, so o dado
  /// pessoal sabe ONDE eles estao neste disco, e o agente precisa dos dois ao mesmo tempo.
  /// Sem caminho, o <c>Path</c> vem null em vez de omitir o subprojeto — saber que o
  /// repositorio existe e nao esta acessivel evita a busca as cegas em disco que ja levou
  /// agente a escrever no repositorio errado (RIC-235).</para>
  /// </summary>
  private static IReadOnlyList<SessionContextSubProjectDto> BuildSubProjects(
    IReadOnlyDictionary<Guid, Domain.Aggregates.Project.Project> projectMap,
    Domain.Aggregates.User.UserProjectMembership? membership,
    Guid? activeProjectId)
  {
    if (activeProjectId is not { } projectId
      || !projectMap.TryGetValue(projectId, out var project))
      return Array.Empty<SessionContextSubProjectDto>();

    var pathBySubProject = membership?.SubProjectPaths
      .Where(p => p.IsActive && p.SubProjectId is not null)
      .GroupBy(p => p.SubProjectId!.Value)
      .ToDictionary(g => g.Key, g => g.First());

    return project.SubProjects
      .Where(sub => sub.IsActive)
      .Select(sub =>
      {
        var known = pathBySubProject is not null
          && pathBySubProject.TryGetValue(sub.Id.Value, out var found) ? found : null;

        return new SessionContextSubProjectDto(
          sub.Id.Value.ToString(),
          sub.Name,
          sub.DisplayName,
          sub.StackKey,
          sub.IsDefault,
          known?.Path,
          known?.IsDefaultForAI ?? false);
      })
      .ToArray();
  }

  /// <summary>
  /// Workflows oferecidos na sessao: os do projeto ativo mais o catalogo compartilhado
  /// (<c>Workflow.ProjectId</c> null, RIC-87). Sem projeto ativo, colecao vazia — oferecer
  /// o catalogo inteiro seria apresentar workflow de outro projeto como se fosse escolha
  /// legitima.
  ///
  /// <para>Sem filtro de catalogo: o titulo, o "quando usar" e as fases vem do cadastro (nome,
  /// descricao e grafo), entao todo workflow ativo e uma opcao. Antes, workflow sem texto de
  /// catalogo digitado sumia da lista sem aviso.</para>
  ///
  /// <para>O workflow Harness fica de fora: ele nao e opcao de execucao, e o nome que a atividade
  /// recebe quando a propria sessao do harness a conduz.</para>
  /// </summary>
  private async Task<IReadOnlyList<SessionContextWorkflowDto>> BuildWorkflowsAsync(
    Guid? activeProjectId, CancellationToken ct)
  {
    if (activeProjectId is not { } projectId)
      return Array.Empty<SessionContextWorkflowDto>();

    var workflows = await _workflows.FindAsync(new ActiveWorkflowSpecification(), ct);

    return workflows
      .Where(w => (w.ProjectId is null || w.ProjectId == projectId) && !w.IsHarness)
      .OrderBy(w => w.CatalogTitle, StringComparer.OrdinalIgnoreCase)
      .Select(w => new SessionContextWorkflowDto(
        w.Id.Value.ToString(),
        w.Name,
        w.CatalogTitle!,
        w.CatalogUseWhen,
        w.CatalogPhases.ToArray(),
        w.ProjectId is null))
      .ToArray();
  }
}
