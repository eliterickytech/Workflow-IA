using MediatR;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Users;

public class SetDefaultLlmProviderCommandHandler
  : IRequestHandler<SetDefaultLlmProviderCommand, string?>
{
  private readonly IUserRepository _repository;
  private readonly IAiProviderRepository _providers;

  public SetDefaultLlmProviderCommandHandler(IUserRepository repository, IAiProviderRepository providers)
  {
    _repository = repository;
    _providers = providers;
  }

  public async Task<string?> Handle(SetDefaultLlmProviderCommand command, CancellationToken ct)
  {
    UserId userId;
    try
    {
      userId = UserId.FromString(command.UserId);
    }
    catch (FormatException)
    {
      throw new UserNotFoundException(command.UserId);
    }

    var user = await _repository.GetByIdAsync(userId, ct)
      ?? throw new UserNotFoundException(command.UserId);

    if (string.IsNullOrWhiteSpace(command.ProviderId))
      throw new DomainException(
        "A LLM default e obrigatoria e nao pode ser removida. Para troca-la, escolha outro provider.");

    if (!Guid.TryParse(command.ProviderId, out var providerGuid))
      throw new DomainException($"LlmProviderId invalido: '{command.ProviderId}'.");

    var providerId = new AiProviderId(providerGuid);

    var provider = await _providers.GetByIdAsync(providerId, ct);
    if (provider is null || !provider.IsActive)
      throw new DomainException(
        "So e possivel ligar um provider LLM cadastrado e ativo no catalogo.");

    user.SetDefaultLlmProvider(providerId);
    await _repository.UpdateAsync(user, ct);

    return user.DefaultLlmProviderId?.Value.ToString();
  }
}
