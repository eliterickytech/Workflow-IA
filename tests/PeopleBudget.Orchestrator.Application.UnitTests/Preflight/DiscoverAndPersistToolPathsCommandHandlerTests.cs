using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Commands.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Preflight;

public class DiscoverAndPersistToolPathsCommandHandlerTests
{
  private readonly ICliPathDiscoveryService _discovery = Substitute.For<ICliPathDiscoveryService>();
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserCliPathService _paths = Substitute.For<IUserCliPathService>();

  private DiscoverAndPersistToolPathsCommandHandler Sut() => new(_discovery, _currentUser, _paths);

  [Fact]
  public async Task Handle_ShouldPersistirSomenteOsEncontrados()
  {
    var userId = Guid.NewGuid();
    _currentUser.UserId.Returns(userId);
    _discovery.DiscoverAsync(Arg.Any<CancellationToken>()).Returns(new List<ToolPathDiscovery>
    {
      new("copilot", @"C:\x\copilot.cmd", true),
      new("gemini", null, false),
    });
    _paths.SaveAsync(userId, Arg.Any<IReadOnlyDictionary<string, string?>>(), Arg.Any<CancellationToken>())
      .Returns(new List<ToolPathItemDto> { new("copilot", @"C:\x\copilot.cmd", true) });

    var result = await Sut().Handle(new DiscoverAndPersistToolPathsCommand(), CancellationToken.None);

    Assert.Equal(1, result.Persisted);
    Assert.Equal(2, result.Items.Count);
    await _paths.Received(1).SaveAsync(
      userId,
      Arg.Is<IReadOnlyDictionary<string, string?>>(
        map => map.Count == 1 && map["copilot"] == @"C:\x\copilot.cmd"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_Throws_WhenNoAuthenticatedUser()
  {
    _currentUser.UserId.Returns((Guid?)null);

    await Assert.ThrowsAsync<PeopleBudget.Orchestrator.Domain.Exceptions.DomainException>(
      () => Sut().Handle(new DiscoverAndPersistToolPathsCommand(), CancellationToken.None));
  }
}
