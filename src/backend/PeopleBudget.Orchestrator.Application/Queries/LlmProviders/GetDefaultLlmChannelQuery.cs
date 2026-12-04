using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Queries.LlmProviders;

/// <summary>Canal de execucao da LLM DEFAULT do usuario atual ("None" | "ApiKey" | "Cli"),
/// a partir do snapshot no aggregate (sem probe). A UI usa para habilitar/desabilitar os
/// fluxos que dependem da LLM (Pergunte para a IA, Refinamento): "None" = desabilitar.</summary>
public record GetDefaultLlmChannelQuery : IRequest<string>;

public class GetDefaultLlmChannelQueryHandler : IRequestHandler<GetDefaultLlmChannelQuery, string>
{
  private readonly ICurrentUserService _currentUser;
  private readonly IUserRepository _users;

  public GetDefaultLlmChannelQueryHandler(ICurrentUserService currentUser, IUserRepository users)
  {
    _currentUser = currentUser;
    _users = users;
  }

  public async Task<string> Handle(GetDefaultLlmChannelQuery query, CancellationToken ct)
  {
    if (_currentUser.UserId is not { } userId)
      return ELlmChannel.None.ToString();

    var user = await _users.GetByIdAsync(new UserId(userId), ct);
    return (user?.ResolveDefaultLlmChannel() ?? ELlmChannel.None).ToString();
  }
}
