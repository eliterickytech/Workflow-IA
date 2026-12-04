using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Commands.Preflight;

/// <summary>
/// Descobre os caminhos das ferramentas nesta maquina e PERSISTE os encontrados no usuario
/// autenticado, cada um na sua residencia (via <see cref="IUserCliPathService"/>). Idempotente.
/// A descoberta so oferece candidatos ja filtrados pela lista de binarios aceitos — nao ha
/// como ela gravar um homonimo de outro produto (RIC-156).
/// </summary>
public sealed record DiscoverAndPersistToolPathsCommand : IRequest<ToolPathsResultDto>;

public sealed class DiscoverAndPersistToolPathsCommandHandler
  : IRequestHandler<DiscoverAndPersistToolPathsCommand, ToolPathsResultDto>
{
  private readonly ICliPathDiscoveryService _discovery;
  private readonly ICurrentUserService _currentUser;
  private readonly IUserCliPathService _paths;

  public DiscoverAndPersistToolPathsCommandHandler(
    ICliPathDiscoveryService discovery,
    ICurrentUserService currentUser,
    IUserCliPathService paths)
  {
    _discovery = discovery;
    _currentUser = currentUser;
    _paths = paths;
  }

  public async Task<ToolPathsResultDto> Handle(
    DiscoverAndPersistToolPathsCommand request, CancellationToken ct)
  {
    if (_currentUser.UserId is not Guid userId)
      throw new DomainException("Sem usuario autenticado para persistir os caminhos de ferramentas.");

    var discoveries = await _discovery.DiscoverAsync(ct);

    var found = discoveries
      .Where(discovery => discovery.Found && !string.IsNullOrWhiteSpace(discovery.Path))
      .ToDictionary(discovery => discovery.Tool, discovery => (string?)discovery.Path,
        StringComparer.OrdinalIgnoreCase);

    await _paths.SaveAsync(userId, found, ct);

    var items = discoveries
      .Select(discovery => new ToolPathItemDto(discovery.Tool, discovery.Path, discovery.Found))
      .ToList();

    return new ToolPathsResultDto(items, found.Count);
  }
}
