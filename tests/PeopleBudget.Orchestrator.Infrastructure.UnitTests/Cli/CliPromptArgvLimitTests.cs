using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Infrastructure.Cli;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>
/// O prompt ia inteiro em argv e o Windows corta a linha de comando em 32767 caracteres
/// (Win32 206). Com a conversa carregando o pacote SDD, o Spec Assistant passou a falhar
/// em TODO turno, e o mesmo teto atinge a execucao de workflow e o Q&amp;A — todos passam por
/// <c>RunToCompletionAsync</c> (RIC-120).
/// </summary>
public class CliPromptArgvLimitTests
{
  private static CliSessionManager NewManager() => new(
    ResolverComPath(),
    new CliApprovalLaunch(Options.Create(new ApprovalLaunchOptions())),
    Substitute.For<ICliSessionUserResolver>(),
    Substitute.For<IUserToolPaths>(),
    NullLogger<CliSessionManager>.Instance,
    LaunchSemTools());

  /// <summary>
  /// CLI sem stdin validado precisa falhar dizendo o QUE aconteceu. Antes a excecao vinha
  /// do spawn e o log mandava conferir o caminho do executavel — que estava correto.
  /// </summary>

  /// <summary>
  /// Launch de sessao restrita sem dono: <c>ArgsFor</c> devolve null e o manager segue o
  /// caminho normal. Estes testes cobrem o manager, nao o modo Base de dados.
  /// </summary>
  private static CliScriptSessionLaunch LaunchSemTools()
    => new(
      new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      new ConfigurationBuilder().Build());

  [Fact]
  public async Task RunToCompletion_PromptAcimaDoLimiteSemStdin_FalhaComMensagemQueExplica()
  {
    var manager = NewManager();
    var prompt = new string('x', CliSessionManager.PromptArgvLimit + 1);

    var ex = await Assert.ThrowsAsync<DomainException>(
      () => manager.RunToCompletionAsync("act", "gemini", prompt, Path.GetTempPath()));

    Assert.Contains(prompt.Length.ToString("N0"), ex.Message);
    Assert.Contains(CliSessionManager.PromptArgvLimit.ToString("N0"), ex.Message);
    Assert.Contains("outro provider", ex.Message);
    Assert.Contains("gemini", ex.Message);
    Assert.Contains("stdin", ex.Message);
    Assert.DoesNotContain("Cli:Executables", ex.Message);
  }

  /// <summary>
  /// O limite precisa ficar abaixo do teto real do Windows (32767) com folga para o
  /// executavel, as flags e o quoting que acompanham o prompt na mesma linha.
  /// </summary>
  [Fact]
  public void PromptArgvLimit_FicaAbaixoDoTetoDoWindowsComFolga()
  {
    Assert.True(CliSessionManager.PromptArgvLimit < 32767);
    Assert.True(CliSessionManager.PromptArgvLimit >= 20000);
  }

  /// <summary>Resolvedor real sobre um appsettings vazio: cai no PATH, como em producao.</summary>
  private static ICliExecutableResolver ResolverComPath()
    => new CliExecutableResolver(
      Options.Create(new CliLauncherOptions()),
      new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      Substitute.For<ICliSessionUserResolver>(),
      new UserToolPaths());
}
