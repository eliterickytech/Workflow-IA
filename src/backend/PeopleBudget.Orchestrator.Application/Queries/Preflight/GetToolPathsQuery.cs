using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Queries.Preflight;

/// <summary>Le os caminhos de ferramentas JA cadastrados do usuario autenticado (sem rodar
/// descoberta), unificando as duas residencias. Serve para a tela de Ambiente e para o gate
/// decidir se precisa pedir configuracao (RIC-156).</summary>
public sealed record GetToolPathsQuery : IRequest<ToolPathsResultDto>;

public sealed class GetToolPathsQueryHandler : IRequestHandler<GetToolPathsQuery, ToolPathsResultDto>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IUserCliPathService _paths;

  public GetToolPathsQueryHandler(ICurrentUserService currentUser, IUserCliPathService paths)
  {
    _currentUser = currentUser;
    _paths = paths;
  }

  public async Task<ToolPathsResultDto> Handle(GetToolPathsQuery request, CancellationToken ct)
  {
    if (_currentUser.UserId is not Guid userId)
      throw new DomainException("Sem usuario autenticado para ler os caminhos de ferramentas.");

    var items = await _paths.GetAsync(userId, ct);
    return new ToolPathsResultDto(items, items.Count);
  }
}
