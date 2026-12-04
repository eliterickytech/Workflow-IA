using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>
/// Troca o projeto ativo da sessao SEM novo login: re-emite o JWT com o
/// <c>projectId</c> do projeto alvo (e a claim <c>globalAdmin</c> preservada).
/// So permite projetos com vinculo ativo/liberado do usuario — o escopo nunca
/// e ampliado por esta operacao.
/// </summary>
public record SwitchAreaCommand(Guid UserId, Guid ProjectId) : IRequest<LoginResponse>;
