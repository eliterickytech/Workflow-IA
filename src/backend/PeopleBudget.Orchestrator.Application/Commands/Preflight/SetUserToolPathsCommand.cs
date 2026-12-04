using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Commands.Preflight;

/// <summary>
/// Salva os caminhos das ferramentas informados MANUALMENTE pelo usuario na tela
/// Configuracao pessoal &gt; Ambiente (RIC-169). O roteamento por residencia (CLIs de LLM em
/// <c>llmProviders[].resolvedPath</c>, ambiente em <c>resolvedToolPaths</c>), a validacao do
/// binario e a atualizacao do cache ficam no <see cref="IUserCliPathService"/>.
/// </summary>
public sealed record SetUserToolPathsCommand(IReadOnlyDictionary<string, string?> Paths)
  : IRequest<ToolPathsResultDto>;

public sealed class SetUserToolPathsCommandHandler
  : IRequestHandler<SetUserToolPathsCommand, ToolPathsResultDto>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IUserCliPathService _paths;

  public SetUserToolPathsCommandHandler(ICurrentUserService currentUser, IUserCliPathService paths)
  {
    _currentUser = currentUser;
    _paths = paths;
  }

  public async Task<ToolPathsResultDto> Handle(SetUserToolPathsCommand request, CancellationToken ct)
  {
    if (_currentUser.UserId is not Guid userId)
      throw new DomainException("Sem usuario autenticado para salvar os caminhos de ferramentas.");

    var items = await _paths.SaveAsync(userId, request.Paths, ct);
    return new ToolPathsResultDto(items, items.Count);
  }
}
