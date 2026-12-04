using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Queries.LlmProviders;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using DomainUser = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using UserLlmProviderRef = PeopleBudget.Orchestrator.Domain.Aggregates.User.UserLlmProviderRef;

namespace PeopleBudget.Orchestrator.Application.UnitTests.LlmProviders;

public class GetDefaultLlmChannelQueryHandlerTests
{
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserRepository _users = Substitute.For<IUserRepository>();

  private GetDefaultLlmChannelQueryHandler Sut() => new(_currentUser, _users);

  [Fact]
  public async Task Handle_NoAuthenticatedUser_ReturnsNone()
  {
    _currentUser.UserId.Returns((Guid?)null);

    var result = await Sut().Handle(new GetDefaultLlmChannelQuery(), CancellationToken.None);

    Assert.Equal("None", result);
  }

  [Fact]
  public async Task Handle_DefaultCliAuthenticated_ReturnsCli()
  {
    var providerId = AiProviderId.CreateNew();
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    var reference = UserLlmProviderRef.Create(providerId);
    reference.SetReadiness(installed: true, authenticated: true,detail: null);
    user.Projects.First().SetLlmProviders(new[] { reference });
    user.SetDefaultLlmProvider(providerId);

    _currentUser.UserId.Returns(user.Id.Value);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await Sut().Handle(new GetDefaultLlmChannelQuery(), CancellationToken.None);

    Assert.Equal("Cli", result);
  }

  [Fact]
  public async Task Handle_DefaultHasApiToken_ReturnsApiKey()
  {
    var providerId = AiProviderId.CreateNew();
    var user = DomainUser.CreateLocal("dev@totvs.com.br", "Dev", "hash");
    user.Projects.First().SetLlmProviders(new[] { UserLlmProviderRef.Create(providerId, "cipher") });
    user.SetDefaultLlmProvider(providerId);

    _currentUser.UserId.Returns(user.Id.Value);
    _users.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(user);

    var result = await Sut().Handle(new GetDefaultLlmChannelQuery(), CancellationToken.None);

    Assert.Equal("ApiKey", result);
  }
}
