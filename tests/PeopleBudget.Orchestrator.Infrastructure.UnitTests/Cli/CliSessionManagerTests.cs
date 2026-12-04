using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

// CliSessionManager: Start/RunToCompletion spawnam PTY real (nao unit-testavel).
// Cobrimos as operacoes sobre sessoes inexistentes (retornos negativos) e o
// GetActiveSessionForActivity / DisposeAsync sem sessoes ativas.
public class CliSessionManagerTests
{
  private static CliSessionManager Sut()
    => new(
      ResolverComPath(),
      new CliApprovalLaunch(Options.Create(new ApprovalLaunchOptions())),
      Substitute.For<ICliSessionUserResolver>(),
      Substitute.For<IUserToolPaths>(),
      Substitute.For<ILogger<CliSessionManager>>(),
      LaunchSemTools());


  /// <summary>
  /// Launch de sessao restrita sem dono: <c>ArgsFor</c> devolve null e o manager segue o
  /// caminho normal. Estes testes cobrem o manager, nao o modo Base de dados.
  /// </summary>
  private static CliScriptSessionLaunch LaunchSemTools()
    => new(
      new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      new ConfigurationBuilder().Build());

  [Fact]
  public void SendInput_UnknownSession_ReturnsFalse()
    => Assert.False(Sut().SendInput("nope", "texto"));

  [Fact]
  public void Stop_UnknownSession_ReturnsFalse()
    => Assert.False(Sut().Stop("nope"));

  [Fact]
  public void Resize_UnknownSession_ReturnsFalse()
    => Assert.False(Sut().Resize("nope", 80, 24));

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void GetActiveSessionForActivity_BlankActivity_ReturnsNull(string? activityId)
    => Assert.Null(Sut().GetActiveSessionForActivity(activityId!));

  [Fact]
  public void GetActiveSessionForActivity_NoSessions_ReturnsNull()
    => Assert.Null(Sut().GetActiveSessionForActivity("atividade-x"));

  [Fact]
  public async Task DisposeAsync_WithoutSessions_CompletesWithoutThrowing()
  {
    var sut = Sut();

    await sut.DisposeAsync();
  }

  /// <summary>Resolvedor real sobre um appsettings vazio: cai no PATH, como em producao.</summary>
  private static ICliExecutableResolver ResolverComPath()
    => new CliExecutableResolver(
      Options.Create(new CliLauncherOptions()),
      new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      Substitute.For<ICliSessionUserResolver>(),
      new UserToolPaths());
}
