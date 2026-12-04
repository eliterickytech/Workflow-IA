using NSubstitute;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Commands.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Preflight;

/// <summary>
/// O handler e uma casca: quem roteia por residencia, valida o binario e atualiza o cache e o
/// <see cref="IUserCliPathService"/> (coberto em <c>UserCliPathServiceTests</c>). Aqui so se
/// verifica a delegacao e o gate de usuario autenticado.
/// </summary>
public class SetUserToolPathsCommandHandlerTests
{
  private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
  private readonly IUserCliPathService _paths = Substitute.For<IUserCliPathService>();

  private SetUserToolPathsCommandHandler NewHandler() => new(_currentUser, _paths);

  [Fact]
  public async Task Handle_ShouldDelegarAoServicoDeCaminhos()
  {
    var userId = Guid.NewGuid();
    _currentUser.UserId.Returns(userId);

    var input = new Dictionary<string, string?>
    {
      ["NODE"] = @"C:\node.exe",
      ["copilot"] = @"C:\npm\copilot.cmd",
    };

    _paths.SaveAsync(userId, Arg.Any<IReadOnlyDictionary<string, string?>>(), Arg.Any<CancellationToken>())
      .Returns(new List<ToolPathItemDto>
      {
        new("copilot", @"C:\npm\copilot.cmd", true),
        new("node", @"C:\node.exe", true),
      });

    var result = await NewHandler().Handle(new SetUserToolPathsCommand(input), CancellationToken.None);

    Assert.Equal(2, result.Persisted);
    await _paths.Received(1).SaveAsync(userId, input, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task Handle_SemUsuarioAutenticado_ShouldLancar()
  {
    _currentUser.UserId.Returns((Guid?)null);

    await Assert.ThrowsAsync<DomainException>(() => NewHandler().Handle(
      new SetUserToolPathsCommand(new Dictionary<string, string?>()), CancellationToken.None));
  }
}
