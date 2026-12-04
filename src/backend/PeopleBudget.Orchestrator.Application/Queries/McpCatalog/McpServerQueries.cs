using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.McpCatalog;

public record ListMcpServersQuery(Guid? ProjectId = null) : IRequest<IReadOnlyList<McpServerDto>>;
public record GetMcpServerByIdQuery(string Id) : IRequest<McpServerDto>;

public class McpServerQueryHandlers :
  IRequestHandler<ListMcpServersQuery, IReadOnlyList<McpServerDto>>,
  IRequestHandler<GetMcpServerByIdQuery, McpServerDto>
{
  private readonly IMcpServerRepository _repository;
  private readonly ICurrentUserService _currentUser;

  public McpServerQueryHandlers(IMcpServerRepository repository, ICurrentUserService currentUser)
  {
    _repository = repository;
    _currentUser = currentUser;
  }

  public async Task<IReadOnlyList<McpServerDto>> Handle(ListMcpServersQuery query, CancellationToken ct)
  {
    var servers = await _repository.ListAllAsync(ct);

    var scope = await _currentUser.GetProjectScopeAsync(query.ProjectId, ct);
    return servers.ApplyScope(scope)
      .Select(s => s.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, s.ProjectId) })
      .ToList();
  }

  public async Task<McpServerDto> Handle(GetMcpServerByIdQuery query, CancellationToken ct)
  {
    var server = await _repository.GetByIdAsync(McpServerId.FromString(query.Id), ct)
      ?? throw new DomainException($"Servidor MCP '{query.Id}' nao encontrado.");
    return server.ToDto() with { CanEdit = CatalogWritePolicy.CanEdit(_currentUser, server.ProjectId) };
  }
}
