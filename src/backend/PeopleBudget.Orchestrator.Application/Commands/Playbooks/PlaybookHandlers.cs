using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.Playbooks;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PlaybookAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Playbook.Playbook;

namespace PeopleBudget.Orchestrator.Application.Commands.Playbooks;

/// <summary>
/// CRUD dos playbooks, sempre no escopo ESTRITO de projeto
/// (<see cref="OwnedProjectScopeExtensions"/>): item de outro projeto responde como inexistente.
/// Titulo e unico por projeto, sem diferenciar maiusculas.
/// </summary>
public class PlaybookHandlers :
  IRequestHandler<ListPlaybooksQuery, IReadOnlyList<PlaybookDto>>,
  IRequestHandler<GetPlaybookByIdQuery, PlaybookDto?>,
  IRequestHandler<CreatePlaybookCommand, PlaybookDto>,
  IRequestHandler<UpdatePlaybookCommand, PlaybookDto?>,
  IRequestHandler<DeletePlaybookCommand, bool>
{
  private readonly IPlaybookRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public PlaybookHandlers(IPlaybookRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<PlaybookDto>> Handle(ListPlaybooksQuery q, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(q.ProjectId, ct);
    if (scope.IsEmpty)
      return Array.Empty<PlaybookDto>();

    var list = await _repository.ListAsync(scope.ProjectFilter(), q.IsActive, ct);
    return list.Where(p => scope.AllowsOwned(p.ProjectId)).Select(ToDto).ToList();
  }

  public async Task<PlaybookDto?> Handle(GetPlaybookByIdQuery q, CancellationToken ct)
  {
    var playbook = await LoadVisibleAsync(q.Id, q.ProjectId, ct);
    return playbook is null ? null : ToDto(playbook);
  }

  public async Task<PlaybookDto> Handle(CreatePlaybookCommand cmd, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(cmd.ProjectId, ct);
    if (!scope.AllowsOwned(cmd.ProjectId))
      throw new SharedCatalogForbiddenException("Projeto fora do seu escopo.");

    var request = cmd.Request;
    if (!string.IsNullOrWhiteSpace(request.Title)
        && await _repository.TitleExistsAsync(cmd.ProjectId, request.Title, null, ct))
      throw new DomainException($"Ja existe um playbook com o titulo '{request.Title.Trim()}' neste projeto.");

    var playbook = PlaybookAggregate.Create(
      cmd.ProjectId,
      request.Title,
      request.Objective,
      request.Trigger,
      request.Steps,
      request.Tags,
      request.SourceIssue,
      ParseGuid(request.SourceExecutionId),
      cmd.ActorUserId);

    await _repository.AddAsync(playbook, ct);
    return ToDto(playbook);
  }

  public async Task<PlaybookDto?> Handle(UpdatePlaybookCommand cmd, CancellationToken ct)
  {
    var playbook = await LoadVisibleAsync(cmd.Id, cmd.ProjectId, ct);
    if (playbook is null)
      return null;

    var request = cmd.Request;
    if (!string.IsNullOrWhiteSpace(request.Title)
        && !string.Equals(request.Title.Trim(), playbook.Title, StringComparison.OrdinalIgnoreCase)
        && await _repository.TitleExistsAsync(playbook.ProjectId ?? Guid.Empty, request.Title, playbook.Id, ct))
      throw new DomainException($"Ja existe um playbook com o titulo '{request.Title.Trim()}' neste projeto.");

    playbook.Update(
      request.Title,
      request.Objective ?? playbook.Objective,
      request.Trigger ?? playbook.Trigger,
      request.Steps,
      request.Tags,
      request.SourceIssue ?? playbook.SourceIssue,
      cmd.ActorUserId);

    if (request.IsActive is bool active)
    {
      if (active) playbook.Activate(cmd.ActorUserId);
      else playbook.Deactivate(cmd.ActorUserId);
    }

    await _repository.UpdateAsync(playbook, ct);
    return ToDto(playbook);
  }

  public async Task<bool> Handle(DeletePlaybookCommand cmd, CancellationToken ct)
  {
    var playbook = await LoadVisibleAsync(cmd.Id, cmd.ProjectId, ct);
    if (playbook is null)
      return false;

    playbook.Deactivate(cmd.ActorUserId);
    await _repository.UpdateAsync(playbook, ct);
    return true;
  }

  private async Task<PlaybookAggregate?> LoadVisibleAsync(Guid id, Guid? projectId, CancellationToken ct)
  {
    var playbook = await _repository.GetByIdAsync(id, ct);
    if (playbook is null)
      return null;

    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);
    return scope.AllowsOwned(playbook.ProjectId) ? playbook : null;
  }

  private static Guid? ParseGuid(string? value)
    => Guid.TryParse(value, out var parsed) && parsed != Guid.Empty ? parsed : null;

  private static PlaybookDto ToDto(PlaybookAggregate p) => new(
    p.Id.ToString(),
    p.ProjectId?.ToString(),
    p.Title,
    p.Objective,
    p.Trigger,
    p.Steps,
    p.Tags,
    p.SourceIssue,
    p.SourceExecutionId?.ToString(),
    p.IsActive,
    p.CreatedAt,
    p.UpdatedAt);
}
