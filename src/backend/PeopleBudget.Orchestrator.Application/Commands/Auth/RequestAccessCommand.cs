using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>Auto-cadastro publico ("Solicitar acesso"). Cria a pessoa inativa,
/// aguardando ativacao por um administrador.</summary>
public record RequestAccessCommand(RequestAccessRequest Request) : IRequest<RequestAccessResult>;
