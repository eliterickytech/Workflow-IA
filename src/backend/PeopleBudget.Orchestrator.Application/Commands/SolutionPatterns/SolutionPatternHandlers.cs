using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Queries.SolutionPatterns;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using SolutionPatternAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern.SolutionPattern;

namespace PeopleBudget.Orchestrator.Application.Commands.SolutionPatterns;

/// <summary>
/// CRUD dos padroes de solucao, sempre no escopo ESTRITO de projeto
/// (<see cref="OwnedProjectScopeExtensions"/>): item de outro projeto responde como inexistente.
/// Titulo e unico por projeto, sem diferenciar maiusculas.
/// </summary>
public class SolutionPatternHandlers :
  IRequestHandler<ListSolutionPatternsQuery, IReadOnlyList<SolutionPatternDto>>,
  IRequestHandler<GetSolutionPatternByIdQuery, SolutionPatternDto?>,
  IRequestHandler<CreateSolutionPatternCommand, SolutionPatternDto>,
  IRequestHandler<UpdateSolutionPatternCommand, SolutionPatternDto?>,
  IRequestHandler<DeleteSolutionPatternCommand, bool>
{
  private readonly ISolutionPatternRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public SolutionPatternHandlers(ISolutionPatternRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<SolutionPatternDto>> Handle(ListSolutionPatternsQuery q, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(q.ProjectId, ct);
    if (scope.IsEmpty)
      return Array.Empty<SolutionPatternDto>();

    var list = await _repository.ListAsync(scope.ProjectFilter(), q.IsActive, ct);
    return list.Where(p => scope.AllowsOwned(p.ProjectId)).Select(ToDto).ToList();
  }

  public async Task<SolutionPatternDto?> Handle(GetSolutionPatternByIdQuery q, CancellationToken ct)
  {
    var pattern = await LoadVisibleAsync(q.Id, q.ProjectId, ct);
    return pattern is null ? null : ToDto(pattern);
  }

  public async Task<SolutionPatternDto> Handle(CreateSolutionPatternCommand cmd, CancellationToken ct)
  {
    var scope = await _currentUser.GetProjectScopeAsync(cmd.ProjectId, ct);
    if (!scope.AllowsOwned(cmd.ProjectId))
      throw new SharedCatalogForbiddenException("Projeto fora do seu escopo.");

    var request = cmd.Request;
    if (!string.IsNullOrWhiteSpace(request.Title)
        && await _repository.TitleExistsAsync(cmd.ProjectId, request.Title, null, ct))
      throw new DomainException($"Ja existe um padrao de solucao com o titulo '{request.Title.Trim()}' neste projeto.");

    var pattern = SolutionPatternAggregate.Create(
      cmd.ProjectId,
      request.Title,
      request.Problem,
      request.Solution,
      request.Applicability,
      request.Tags,
      request.SourceIssue,
      ParseGuid(request.SourceExecutionId),
      cmd.ActorUserId);

    await _repository.AddAsync(pattern, ct);
    return ToDto(pattern);
  }

  public async Task<SolutionPatternDto?> Handle(UpdateSolutionPatternCommand cmd, CancellationToken ct)
  {
    var pattern = await LoadVisibleAsync(cmd.Id, cmd.ProjectId, ct);
    if (pattern is null)
      return null;

    var request = cmd.Request;
    if (!string.IsNullOrWhiteSpace(request.Title)
        && !string.Equals(request.Title.Trim(), pattern.Title, StringComparison.OrdinalIgnoreCase)
        && await _repository.TitleExistsAsync(pattern.ProjectId ?? Guid.Empty, request.Title, pattern.Id, ct))
      throw new DomainException($"Ja existe um padrao de solucao com o titulo '{request.Title.Trim()}' neste projeto.");

    pattern.Update(
      request.Title,
      request.Problem,
      request.Solution,
      request.Applicability ?? pattern.Applicability,
      request.Tags,
      request.SourceIssue ?? pattern.SourceIssue,
      cmd.ActorUserId);

    if (request.IsActive is bool active)
    {
      if (active) pattern.Activate(cmd.ActorUserId);
      else pattern.Deactivate(cmd.ActorUserId);
    }

    await _repository.UpdateAsync(pattern, ct);
    return ToDto(pattern);
  }

  public async Task<bool> Handle(DeleteSolutionPatternCommand cmd, CancellationToken ct)
  {
    var pattern = await LoadVisibleAsync(cmd.Id, cmd.ProjectId, ct);
    if (pattern is null)
      return false;

    pattern.Deactivate(cmd.ActorUserId);
    await _repository.UpdateAsync(pattern, ct);
    return true;
  }

  private async Task<SolutionPatternAggregate?> LoadVisibleAsync(Guid id, Guid? projectId, CancellationToken ct)
  {
    var pattern = await _repository.GetByIdAsync(id, ct);
    if (pattern is null)
      return null;

    var scope = await _currentUser.GetProjectScopeAsync(projectId, ct);
    return scope.AllowsOwned(pattern.ProjectId) ? pattern : null;
  }

  private static Guid? ParseGuid(string? value)
    => Guid.TryParse(value, out var parsed) && parsed != Guid.Empty ? parsed : null;

  private static SolutionPatternDto ToDto(SolutionPatternAggregate p) => new(
    p.Id.ToString(),
    p.ProjectId?.ToString(),
    p.Title,
    p.Problem,
    p.Solution,
    p.Applicability,
    p.Tags,
    p.SourceIssue,
    p.SourceExecutionId?.ToString(),
    p.IsActive,
    p.CreatedAt,
    p.UpdatedAt);
}
