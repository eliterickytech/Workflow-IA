using MediatR;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.LlmProviders;

/// <summary>
/// Grava <c>authenticated=true</c> (e <c>installed=true</c>) no snapshot de prontidao da CLI
/// em <c>users.projects[].llmProviders[]</c>. Disparado pelo monitor de sessoes de login/smoke
/// quando o PTY confirma a autenticacao — o callback de sucesso da propria CLI ou o exit 0 do
/// subcomando de login — em vez de esperar um reprobe que, no copilot, dependeria de um smoke
/// que pode falhar por motivos alheios ao login.
///
/// <para>Atualiza o ref em TODOS os vinculos que ja o possuem (a credencial da CLI e do
/// host/usuario do SO, nao de um projeto) e NUNCA cria vinculo — conceder provider e ato do
/// admin ou do proprio usuario em Configuracao pessoal, nao um efeito colateral do login.</para>
/// </summary>
public record MarkLlmProviderCliAuthenticatedCommand(Guid UserId, Guid LlmProviderId, string Detail)
  : IRequest<bool>;

public class MarkLlmProviderCliAuthenticatedCommandHandler
  : IRequestHandler<MarkLlmProviderCliAuthenticatedCommand, bool>
{
  private readonly IUserRepository _users;

  public MarkLlmProviderCliAuthenticatedCommandHandler(IUserRepository users)
  {
    _users = users;
  }

  public async Task<bool> Handle(MarkLlmProviderCliAuthenticatedCommand command, CancellationToken ct)
  {
    var user = await _users.GetByIdAsync(new UserId(command.UserId), ct);
    if (user is null) return false;

    var providerId = new AiProviderId(command.LlmProviderId);
    var marked = false;

    foreach (var membership in user.Projects)
    {
      foreach (var providerRef in membership.LlmProviders)
      {
        if (providerRef.LlmProviderId != providerId) continue;
        providerRef.SetReadiness(installed: true, authenticated: true, command.Detail);
        marked = true;
      }
    }

    if (!marked) return false;

    await _users.UpdateAsync(user, ct);
    return true;
  }
}
