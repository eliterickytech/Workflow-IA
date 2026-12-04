using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Queries.Auth;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public class ValidatePasswordSetupTokenQueryHandler
  : IRequestHandler<ValidatePasswordSetupTokenQuery, PasswordSetupInfoDto>
{
  private readonly IUserRepository _repository;

  public ValidatePasswordSetupTokenQueryHandler(IUserRepository repository)
  {
    _repository = repository;
  }

  public async Task<PasswordSetupInfoDto> Handle(ValidatePasswordSetupTokenQuery query, CancellationToken ct)
  {
    var token = (query.Token ?? string.Empty).Trim();
    if (string.IsNullOrEmpty(token))
      throw new InvalidPasswordSetupTokenException();

    var tokenHash = PasswordSetupToken.Hash(token);
    var user = await _repository.GetByPasswordSetupTokenHashAsync(tokenHash, ct)
      ?? throw new InvalidPasswordSetupTokenException();

    var membership = user.Projects
      .FirstOrDefault(m => m.IsPasswordSetupTokenValid(tokenHash, DateTime.UtcNow))
      ?? throw new InvalidPasswordSetupTokenException();

    return new PasswordSetupInfoDto(membership.Email, membership.DisplayName);
  }
}
