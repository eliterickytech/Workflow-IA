using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.PromptTemplates;

public record GetPromptTemplateByIdQuery(string Id) : IRequest<PromptTemplateDto>;

public class GetPromptTemplateByIdQueryHandler : IRequestHandler<GetPromptTemplateByIdQuery, PromptTemplateDto>
{
  private readonly IPromptTemplateRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public GetPromptTemplateByIdQueryHandler(IPromptTemplateRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<PromptTemplateDto> Handle(GetPromptTemplateByIdQuery query, CancellationToken ct)
  {
    var id = new PromptTemplateId(Guid.Parse(query.Id));
    var template = await _repository.GetByIdAsync(id, ct)
      ?? throw new PromptTemplateNotFoundException($"Prompt template '{query.Id}' not found.");

    SharedPromptTemplatePolicy.EnsureCanView(_currentUser, template.ProjectId);

    return template.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, template.ProjectId) };
  }
}
