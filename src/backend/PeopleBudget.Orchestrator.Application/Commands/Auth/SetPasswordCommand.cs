using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

/// <summary>Define a senha no primeiro acesso via token do e-mail. Conclui o
/// primeiro acesso: grava a senha, limpa o token e marca a conta ativa.</summary>
public record SetPasswordCommand(SetPasswordRequest Request) : IRequest<PasswordSetupInfoDto>;
