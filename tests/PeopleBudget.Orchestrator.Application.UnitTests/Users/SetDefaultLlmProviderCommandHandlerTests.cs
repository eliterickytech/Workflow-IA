using NSubstitute;
using PeopleBudget.Orchestrator.Application.Commands.Users;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using ProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Users;

/// <summary>Cobre a escolha single-select do provider LLM default (RIC-139): definir um
/// provider ativo do catalogo, rejeitar null (default OBRIGATORIA, sem desligar), rejeitar
/// inativo/inexistente e usuario inexistente. So um pode estar ligado (um unico campo).</summary>
public class SetDefaultLlmProviderCommandHandlerTests
{
  private readonly IUserRepository _repository = Substitute.For<IUserRepository>();
  private readonly IAiProviderRepository _providers = Substitute.For<IAiProviderRepository>();

  private SetDefaultLlmProviderCommandHandler NewHandler() => new(_repository, _providers);

  private static UserAggregate NewUser()
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User");
    return UserAggregate.CreateWithMembership(membership);
  }

  private void ProviderIsActive() =>
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>())
      .Returns(ProviderAggregate.Create("Anthropic", null, false));

  [Fact]
  public async Task Sets_Default_When_Provider_Active()
  {
    var user = NewUser();
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    ProviderIsActive();
    var target = AiProviderId.CreateNew();

    var result = await NewHandler().Handle(
      new SetDefaultLlmProviderCommand(user.Id.Value.ToString(), target.Value.ToString()), CancellationToken.None);

    Assert.Equal(target.Value.ToString(), result);
    Assert.Equal(target, user.DefaultLlmProviderId);
    await _repository.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Turning_On_Another_Replaces_Previous_Single_Select()
  {
    var user = NewUser();
    var first = AiProviderId.CreateNew();
    var second = AiProviderId.CreateNew();
    user.SetDefaultLlmProvider(first);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    ProviderIsActive();

    await NewHandler().Handle(
      new SetDefaultLlmProviderCommand(user.Id.Value.ToString(), second.Value.ToString()), CancellationToken.None);

    Assert.Equal(second, user.DefaultLlmProviderId);
  }

  [Fact]
  public async Task Throws_When_ProviderId_Null_DefaultIsMandatory()
  {
    var user = NewUser();
    var current = AiProviderId.CreateNew();
    user.SetDefaultLlmProvider(current);
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      new SetDefaultLlmProviderCommand(user.Id.Value.ToString(), null), CancellationToken.None));

    Assert.Equal(current, user.DefaultLlmProviderId);
    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
    await _providers.DidNotReceive().GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Throws_When_Provider_Inactive_Or_Missing()
  {
    var user = NewUser();
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);
    _providers.GetByIdAsync(Arg.Any<AiProviderId>(), Arg.Any<CancellationToken>()).Returns((ProviderAggregate?)null);

    await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      new SetDefaultLlmProviderCommand(user.Id.Value.ToString(), AiProviderId.CreateNew().Value.ToString()),
      CancellationToken.None));

    await _repository.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Throws_UserNotFound_When_User_Missing()
  {
    _repository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);

    await Assert.ThrowsAsync<UserNotFoundException>(() => NewHandler().Handle(
      new SetDefaultLlmProviderCommand(Guid.NewGuid().ToString(), Guid.NewGuid().ToString()),
      CancellationToken.None));
  }
}
