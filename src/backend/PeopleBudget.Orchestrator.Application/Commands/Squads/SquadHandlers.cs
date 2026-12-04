using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Squad;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Queries.Squads;

namespace PeopleBudget.Orchestrator.Application.Commands.Squads;

public class SquadHandlers :
  IRequestHandler<ListSquadsQuery, IReadOnlyList<SquadDto>>,
  IRequestHandler<GetSquadByIdQuery, SquadDto>,
  IRequestHandler<CreateSquadCommand, SquadDto>,
  IRequestHandler<UpdateSquadCommand, SquadDto>,
  IRequestHandler<DeleteSquadCommand, Unit>
{
  private readonly ISquadRepository _repository;
  private readonly IProjectRepository _projects;
  private readonly ICurrentUserService _currentUser;

  public SquadHandlers(ISquadRepository repository, IProjectRepository projects, ICurrentUserService currentUser)
  {
    _repository = repository;
    _projects = projects;
    _currentUser = currentUser;
  }

  /// <summary>Escopos em camadas: projeto (RIC-87) para todos; squad (RIC-184) para
  /// perfil restrito, que ve SOMENTE a(s) propria(s) equipe(s) — sem squad, lista
  /// vazia (regra dura da RIC-181).</summary>
  public async Task<IReadOnlyList<SquadDto>> Handle(ListSquadsQuery q, CancellationToken ct)
  {
    var list = await _repository.ListAsync(q.IsActive, ct);

    var requested = Guid.TryParse(q.ProjectId, out var rp) ? rp : (Guid?)null;
    var scope = await _currentUser.GetProjectScopeAsync(requested, ct);
    if (!scope.AllProjects)
      list = list.Where(s => s.ProjectId == null || scope.Allows(s.ProjectId.Value)).ToList();

    var squadScope = await _currentUser.GetSquadScopeAsync(ct);
    if (squadScope is not null)
      list = list.Where(s => squadScope.Contains(s.Id.Value)).ToList();

    return list.Select(ToDto).ToList();
  }

  public async Task<SquadDto> Handle(GetSquadByIdQuery q, CancellationToken ct)
  {
    var s = await _repository.GetByIdAsync(SquadId.FromString(q.Id), ct)
            ?? throw new DomainException($"Squad '{q.Id}' nao encontrada.");

    var squadScope = await _currentUser.GetSquadScopeAsync(ct);
    if (squadScope is not null && !squadScope.Contains(s.Id.Value))
      throw new DomainException($"Squad '{q.Id}' nao encontrada.");

    return ToDto(s);
  }

  /// <summary>Projeto da squad: o escolhido no formulario (validado) ou, sem escolha
  /// (cliente legado), o projeto ativo do token.</summary>
  public async Task<SquadDto> Handle(CreateSquadCommand cmd, CancellationToken ct)
  {
    var slug = string.IsNullOrWhiteSpace(cmd.Request.Slug)
      ? Slugify(cmd.Request.Name)
      : cmd.Request.Slug;
    var existing = await _repository.GetBySlugAsync(slug, ct);
    if (existing != null)
      throw new DomainException($"Ja existe uma squad com slug '{slug}'.");

    ProjectId? projectId;
    if (cmd.Request.ProjectId is not null)
      projectId = await ResolveAssignableProjectAsync(cmd.Request.ProjectId, ct);
    else
      projectId = !string.IsNullOrWhiteSpace(cmd.ProjectId) && Guid.TryParse(cmd.ProjectId, out var pg)
        ? new ProjectId(pg)
        : null;
    var squad = Squad.Create(cmd.Request.Name, slug, cmd.Request.Description, cmd.ActorUserId, projectId);
    await _repository.AddAsync(squad, ct);
    return ToDto(squad);
  }

  /// <summary>Troca de projeto so quando o pedido difere do atual; mover a squad a tira do
  /// projeto de origem, entao quem move precisa gerir a origem e o destino.</summary>
  public async Task<SquadDto> Handle(UpdateSquadCommand cmd, CancellationToken ct)
  {
    var s = await _repository.GetByIdAsync(SquadId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Squad '{cmd.Id}' nao encontrada.");
    s.Update(cmd.Request.Name ?? s.Name, cmd.Request.Description, cmd.ActorUserId);
    if (cmd.Request.ProjectId is not null && !IsSameProject(cmd.Request.ProjectId, s.ProjectId))
    {
      EnsureCanManage(s.ProjectId);
      var target = await ResolveAssignableProjectAsync(cmd.Request.ProjectId, ct);
      s.AssignProject(target, cmd.ActorUserId);
    }
    if (cmd.Request.IsActive.HasValue)
    {
      if (cmd.Request.IsActive.Value) s.Activate(cmd.ActorUserId);
      else s.Deactivate(cmd.ActorUserId);
    }
    await _repository.UpdateAsync(s, ct);
    return ToDto(s);
  }

  public async Task<Unit> Handle(DeleteSquadCommand cmd, CancellationToken ct)
  {
    var s = await _repository.GetByIdAsync(SquadId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Squad '{cmd.Id}' nao encontrada.");
    s.Deactivate(cmd.ActorUserId);
    await _repository.UpdateAsync(s, ct);
    return Unit.Value;
  }

  /// <summary>Projeto pedido no formulario: texto vazio = squad global; Guid = projeto que
  /// precisa existir. Regra de quem pode, igual a das solicitacoes de acesso: Administrador
  /// Global associa a qualquer projeto (e a global); admin de projeto, so ao projeto ativo.</summary>
  private async Task<ProjectId?> ResolveAssignableProjectAsync(string requested, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(requested))
    {
      EnsureCanManage(null);
      return null;
    }

    if (!Guid.TryParse(requested, out var guid) || guid == Guid.Empty)
      throw new ArgumentException($"Projeto '{requested}' invalido.", "projectId");

    var projectId = new ProjectId(guid);
    EnsureCanManage(projectId);
    _ = await _projects.GetByIdAsync(projectId, ct)
        ?? throw new ArgumentException($"Projeto '{requested}' nao encontrado.", "projectId");
    return projectId;
  }

  private static bool IsSameProject(string requested, ProjectId? current)
    => string.IsNullOrWhiteSpace(requested)
      ? current is null
      : current is not null && Guid.TryParse(requested, out var g) && g == current.Value;

  /// <summary>Squad global (projeto nulo) so o Administrador Global gere; squad de projeto,
  /// o Administrador Global ou o admin desse projeto quando ele e o projeto ativo da sessao.</summary>
  private void EnsureCanManage(ProjectId? projectId)
  {
    if (_currentUser.IsGlobalAdmin) return;
    if (projectId is not null && _currentUser.IsProjectAdmin && _currentUser.ActiveProjectId == projectId.Value) return;
    throw new ProjectAccessDeniedException(projectId?.Value ?? Guid.Empty);
  }

  private static SquadDto ToDto(Squad s) => new(
    s.Id.Value.ToString(), s.Name, s.Slug, s.Description, s.ProjectId?.Value.ToString(), s.IsActive, s.CreatedAt, s.UpdatedAt);

  private static string Slugify(string name)
  {
    var clean = new string(name.Trim().ToLowerInvariant()
      .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
    while (clean.Contains("--")) clean = clean.Replace("--", "-");
    return clean.Trim('-');
  }
}
