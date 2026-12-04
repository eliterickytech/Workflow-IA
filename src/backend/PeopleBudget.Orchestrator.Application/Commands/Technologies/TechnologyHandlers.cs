using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Technology;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Queries.Technologies;

namespace PeopleBudget.Orchestrator.Application.Commands.Technologies;

public class TechnologyHandlers :
  IRequestHandler<ListTechnologiesQuery, IReadOnlyList<TechnologyDto>>,
  IRequestHandler<GetTechnologyByIdQuery, TechnologyDto>,
  IRequestHandler<CreateTechnologyCommand, TechnologyDto>,
  IRequestHandler<UpdateTechnologyCommand, TechnologyDto>,
  IRequestHandler<DeleteTechnologyCommand, Unit>
{
  private readonly ITechnologyRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public TechnologyHandlers(ITechnologyRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<TechnologyDto>> Handle(ListTechnologiesQuery q, CancellationToken ct)
  {
    var list = await _repository.ListAsync(q.IsActive, ct);
    var scope = await _currentUser.GetProjectScopeAsync(q.ProjectId, ct);
    return list.ApplyScope(scope).Select(ToDto).ToList();
  }

  public async Task<TechnologyDto> Handle(GetTechnologyByIdQuery q, CancellationToken ct)
  {
    var t = await _repository.GetByIdAsync(TechnologyId.FromString(q.Id), ct)
            ?? throw new DomainException($"Tecnologia '{q.Id}' nao encontrada.");
    return ToDto(t);
  }

  public async Task<TechnologyDto> Handle(CreateTechnologyCommand cmd, CancellationToken ct)
  {
    var name = (cmd.Request.Name ?? string.Empty).Trim();
    var existing = await _repository.GetByNameAsync(name, ct);
    if (existing != null)
      throw new DomainException($"Ja existe uma tecnologia com o nome '{name}'.");

    var tech = Technology.Create(cmd.Request.Name, cmd.Request.Description, cmd.Request.Color, cmd.Request.Icon, cmd.ActorUserId);
    await _repository.AddAsync(tech, ct);
    return ToDto(tech);
  }

  public async Task<TechnologyDto> Handle(UpdateTechnologyCommand cmd, CancellationToken ct)
  {
    var t = await _repository.GetByIdAsync(TechnologyId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Tecnologia '{cmd.Id}' nao encontrada.");
    t.Update(cmd.Request.Name ?? t.Name, cmd.Request.Description, cmd.Request.Color, cmd.Request.Icon, cmd.ActorUserId);
    if (cmd.Request.IsActive.HasValue)
    {
      if (cmd.Request.IsActive.Value) t.Activate(cmd.ActorUserId);
      else t.Deactivate(cmd.ActorUserId);
    }
    await _repository.UpdateAsync(t, ct);
    return ToDto(t);
  }

  public async Task<Unit> Handle(DeleteTechnologyCommand cmd, CancellationToken ct)
  {
    var t = await _repository.GetByIdAsync(TechnologyId.FromString(cmd.Id), ct)
            ?? throw new DomainException($"Tecnologia '{cmd.Id}' nao encontrada.");
    t.Deactivate(cmd.ActorUserId);
    await _repository.UpdateAsync(t, ct);
    return Unit.Value;
  }

  private static TechnologyDto ToDto(Technology t) => new(
    t.Id.Value.ToString(), t.Name, t.Description, t.Color, t.Icon, t.IsActive, t.CreatedAt, t.UpdatedAt);
}
