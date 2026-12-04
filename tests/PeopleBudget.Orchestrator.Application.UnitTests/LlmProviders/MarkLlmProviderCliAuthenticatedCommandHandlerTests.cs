using NSubstitute;
using PeopleBudget.Orchestrator.Application.Commands.LlmProviders;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;
using UserAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

/// <summary>
/// Cobre o MarkLlmProviderCliAuthenticatedCommand (login/smoke confirmado no PTY): grava
/// authenticated=true em TODOS os vinculos que ja tem o provider, preserva token e caminho,
/// NUNCA cria vinculo novo e nao persiste quando nao ha o que marcar.
/// </summary>
public class MarkLlmProviderCliAuthenticatedCommandHandlerTests
{
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private MarkLlmProviderCliAuthenticatedCommandHandler NewHandler() => new(_users);

  private static UserProjectMembership NewMembership(UserLlmProviderRef? grant = null)
  {
    var membership = UserProjectMembership.Create(ProjectId.CreateNew(), "u@x.com", "hash", null, "User");
    if (grant is not null) membership.SetLlmProviders(new[] { grant });
    return membership;
  }

  [Fact]
  public async Task Handle_GrantedProvider_MarksAuthenticatedAndPersists()
  {
    var provider = AiProviderAggregate.Create("GitHub Copilot", null, false);
    var grant = UserLlmProviderRef.Create(provider.Id);
    grant.SetResolvedPath(@"C:\tools\copilot.cmd");
    grant.SetReadiness(installed: true, authenticated: false, detail: "nao autenticada");
    var user = UserAggregate.CreateWithMembership(NewMembership(grant));
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await NewHandler().Handle(
      new MarkLlmProviderCliAuthenticatedCommand(Guid.NewGuid(), provider.Id.Value, "login ok"), default);

    Assert.True(result);
    Assert.True(grant.Installed);
    Assert.True(grant.Authenticated);
    Assert.Equal("login ok", grant.Detail);
    Assert.Equal(@"C:\tools\copilot.cmd", grant.ResolvedPath);
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ProviderGrantedInTwoMemberships_MarksBoth()
  {
    var provider = AiProviderAggregate.Create("Anthropic", null, false);
    var first = UserLlmProviderRef.Create(provider.Id);
    var second = UserLlmProviderRef.Create(provider.Id);
    var user = UserAggregate.CreateWithMembership(NewMembership(first));
    user.AddMembership(NewMembership(second));
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await NewHandler().Handle(
      new MarkLlmProviderCliAuthenticatedCommand(Guid.NewGuid(), provider.Id.Value, "login ok"), default);

    Assert.True(result);
    Assert.True(first.Authenticated);
    Assert.True(second.Authenticated);
    await _users.Received(1).UpdateAsync(user, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_ProviderNotGranted_DoesNotCreateLinkNorPersist()
  {
    var user = UserAggregate.CreateWithMembership(NewMembership());
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await NewHandler().Handle(
      new MarkLlmProviderCliAuthenticatedCommand(Guid.NewGuid(), Guid.NewGuid(), "login ok"), default);

    Assert.False(result);
    Assert.Empty(user.Projects.Single().LlmProviders);
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_UserNotFound_ReturnsFalse()
  {
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);

    var result = await NewHandler().Handle(
      new MarkLlmProviderCliAuthenticatedCommand(Guid.NewGuid(), Guid.NewGuid(), "login ok"), default);

    Assert.False(result);
    await _users.DidNotReceive().UpdateAsync(Arg.Any<UserAggregate>(), Arg.Any<CancellationToken>());
  }
}
