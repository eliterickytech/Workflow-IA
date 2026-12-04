using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.Queries.Auth;

/// <summary>Valida o token de primeiro acesso e devolve para quem e a senha
/// (tela "Definir senha"). Lanca <see cref="InvalidPasswordSetupTokenException"/>
/// se invalido/expirado.</summary>
public record ValidatePasswordSetupTokenQuery(string Token) : IRequest<PasswordSetupInfoDto>;
