using MediatR;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

/// <summary>Corpo da escolha do provider LLM default (RIC-139). <see cref="ProviderId"/>
/// e obrigatorio: a LLM default nao pode ser removida, apenas trocada por outra.</summary>
public record SetDefaultLlmProviderRequest(string? ProviderId);

/// <summary>
/// Define o provider LLM default do usuario (single-select): escolher um substitui
/// o anterior. So permite um provider cadastrado e ativo no catalogo. A default e
/// OBRIGATORIA — ProviderId vazio e rejeitado (nao ha "desligar"). Retorna o id do
/// default resultante.
/// </summary>
public record SetDefaultLlmProviderCommand(
  string UserId,
  string? ProviderId,
  string? ProjectId = null) : IRequest<string?>;
