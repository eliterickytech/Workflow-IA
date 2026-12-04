using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Auth;

public class SetPasswordCommandHandler : IRequestHandler<SetPasswordCommand, PasswordSetupInfoDto>
{
  private readonly IUserRepository _repository;
  private readonly IPasswordHasher _passwordHasher;
  private readonly IPasswordPolicy _passwordPolicy;

  public SetPasswordCommandHandler(
    IUserRepository repository,
    IPasswordHasher passwordHasher,
    IPasswordPolicy passwordPolicy)
  {
    _repository = repository;
    _passwordHasher = passwordHasher;
    _passwordPolicy = passwordPolicy;
  }

  public async Task<PasswordSetupInfoDto> Handle(SetPasswordCommand command, CancellationToken ct)
  {
    var token = (command.Request.Token ?? string.Empty).Trim();
    if (string.IsNullOrEmpty(token))
      throw new InvalidPasswordSetupTokenException();

    var tokenHash = PasswordSetupToken.Hash(token);
    var user = await _repository.GetByPasswordSetupTokenHashAsync(tokenHash, ct)
      ?? throw new InvalidPasswordSetupTokenException();

    var membership = user.Projects
      .FirstOrDefault(m => m.IsPasswordSetupTokenValid(tokenHash, DateTime.UtcNow))
      ?? throw new InvalidPasswordSetupTokenException();

    var policy = _passwordPolicy.Validate(command.Request.Password, membership.Email);
    if (!policy.IsValid)
      throw new WeakPasswordException(string.Join(", ", policy.Errors));

    membership.CompletePasswordSetup(_passwordHasher.Hash(command.Request.Password));
    await _repository.UpdateAsync(user, ct);

    return new PasswordSetupInfoDto(membership.Email, membership.DisplayName);
  }
}
