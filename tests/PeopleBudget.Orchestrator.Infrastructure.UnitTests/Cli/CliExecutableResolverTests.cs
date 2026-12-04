using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.Application.DTOs;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

/// <summary>PATH e global ao processo; estes testes nao podem alterar a descoberta de outros testes.</summary>
[CollectionDefinition("cli-process-path", DisableParallelization = true)]
public sealed class CliProcessPathCollection;

/// <summary>
/// O resolvedor UNICO de executaveis de CLI. Cobre as tres origens (caminho cadastrado do
/// usuario, override do appsettings, PATH) e a lista fechada de binarios por CLI de LLM.
/// </summary>
[Collection("cli-process-path")]
public class CliExecutableResolverTests : IDisposable
{
  [Fact]
  public async Task ResolveAsync_UsesOnlyTheRequestedOwnersConfiguration()
  {
    var firstOwner = Guid.NewGuid();
    var secondOwner = Guid.NewGuid();
    var firstPath = Path.Combine(NewDirWith("codex.cmd"), "codex.cmd");
    var secondPath = Path.Combine(NewDirWith("codex.cmd"), "codex.cmd");
    _paths.GetAsync(firstOwner, Arg.Any<CancellationToken>(), Arg.Any<Guid?>())
      .Returns(new[] { new ToolPathItemDto("codex", firstPath, true) });
    _paths.GetAsync(secondOwner, Arg.Any<CancellationToken>(), Arg.Any<Guid?>())
      .Returns(new[] { new ToolPathItemDto("codex", secondPath, true) });
    var resolver = Sut();
    var results = await Task.WhenAll(
      resolver.ResolveAsync("codex", firstOwner), resolver.ResolveAsync("codex", secondOwner));
    Assert.Equal(firstPath, results[0]!.FullPath);
    Assert.Equal(secondPath, results[1]!.FullPath);
  }

  [Fact]
  public async Task ResolveAsync_ReadsTheDatabaseSourceAgainAfterConfigurationChanges()
  {
    var owner = Guid.NewGuid();
    var project = Guid.NewGuid();
    _sessionUser.Resolve().Returns(owner);
    _sessionUser.ResolveProjectId().Returns(project);
    var firstPath = Path.Combine(NewDirWith("codex.cmd"), "codex.cmd");
    var secondPath = Path.Combine(NewDirWith("codex.cmd"), "codex.cmd");
    _paths.GetAsync(owner, Arg.Any<CancellationToken>(), project)
      .Returns(new[] { new ToolPathItemDto("codex", firstPath, true) });
    var resolver = Sut();
    Assert.Equal(firstPath, (await resolver.ResolveAsync("codex"))!.FullPath);
    _paths.GetAsync(owner, Arg.Any<CancellationToken>(), project)
      .Returns(new[] { new ToolPathItemDto("codex", secondPath, true) });
    Assert.Equal(secondPath, (await resolver.ResolveAsync("codex"))!.FullPath);
    await _paths.Received(2).GetAsync(owner, Arg.Any<CancellationToken>(), project);
  }

  [Fact]
  public async Task ResolveAsync_DatabaseFailureNeverSelectsAMachineFallback()
  {
    var owner = Guid.NewGuid();
    _sessionUser.Resolve().Returns(owner);
    _paths.GetAsync(owner, Arg.Any<CancellationToken>(), Arg.Any<Guid?>())
      .Returns(Task.FromException<IReadOnlyList<ToolPathItemDto>>(new IOException("base indisponivel")));
    var machinePath = Path.Combine(NewDirWith("codex.cmd"), "codex.cmd");
    await Assert.ThrowsAsync<IOException>(() => Sut(new() { ["codex"] = machinePath }).ResolveAsync("codex"));
  }

  private readonly IUserCliPathService _paths = Substitute.For<IUserCliPathService>();
  private readonly ICliSessionUserResolver _sessionUser = Substitute.For<ICliSessionUserResolver>();
  private readonly IUserToolPaths _userToolPaths = Substitute.For<IUserToolPaths>();
  private readonly List<string> _tempDirs = new();
  private readonly string? _originalPath = Environment.GetEnvironmentVariable("PATH");

  public CliExecutableResolverTests()
  {
    _userToolPaths.ComposePath(Arg.Any<string?>()).Returns(call => call.Arg<string?>() ?? string.Empty);
  }

  private CliExecutableResolver Sut(Dictionary<string, string>? executables = null)
    => new(
      Options.Create(new CliLauncherOptions
      {
        Executables = executables ?? new Dictionary<string, string>(),
      }),
      new ServiceCollection().AddSingleton(_paths).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
      _sessionUser,
      _userToolPaths);

  private string NewDirWith(params string[] fileNames)
  {
    var dir = Path.Combine(Path.GetTempPath(), "pb-cli-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    _tempDirs.Add(dir);
    foreach (var name in fileNames) File.WriteAllText(Path.Combine(dir, name), "@echo off\n");
    return dir;
  }

  private static void SetPath(params string[] dirs)
    => Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, dirs));

  public void Dispose()
  {
    Environment.SetEnvironmentVariable("PATH", _originalPath);
    foreach (var dir in _tempDirs)
    {
      try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
    }
  }

  /// <summary>
  /// REGRESSAO principal: a extensao do Copilot para VS Code publica um <c>copilot.bat</c> e o
  /// diretorio dela costuma vir ANTES do diretorio do npm no PATH. A resolucao por ordem de
  /// diretorio escolhia esse <c>.bat</c>; a lista fechada de binarios faz o <c>copilot.cmd</c>
  /// vencer independentemente da posicao no PATH.
  /// </summary>
  [Fact]
  public void Resolve_Copilot_ComBatDoVsCodeAntesNoPath_EscolheOCmd()
  {
    if (!OperatingSystem.IsWindows()) return;

    var vscodeDir = NewDirWith("copilot.bat");
    var npmDir = NewDirWith("copilot.cmd");
    SetPath(vscodeDir, npmDir);

    var resolved = Sut().Resolve("copilot");

    Assert.NotNull(resolved);
    Assert.Equal(Path.Combine(npmDir, "copilot.cmd"), resolved!.FullPath);
    Assert.Equal(ECliExecutableSource.Path, resolved.Source);
  }

  /// <summary>So existe o binario recusado: melhor NAO resolver do que lancar o errado — o
  /// chamador falha com uma mensagem que diz qual binario informar.</summary>
  [Fact]
  public void Resolve_Copilot_ComApenasOBatDoVsCode_NaoResolve()
  {
    if (!OperatingSystem.IsWindows()) return;

    SetPath(NewDirWith("copilot.bat"));

    Assert.Null(Sut().Resolve("copilot"));
  }

  [Fact]
  public void Resolve_Gemini_PrefereExeSobreCmd()
  {
    if (!OperatingSystem.IsWindows()) return;

    var cmdDir = NewDirWith("gemini.cmd");
    var exeDir = NewDirWith("gemini.exe");
    SetPath(cmdDir, exeDir);

    Assert.Equal(Path.Combine(exeDir, "gemini.exe"), Sut().Resolve("gemini")!.FullPath);
  }

  /// <summary>
  /// Regressao (DRHOPERACAO-515 / worker): o npm instala, no mesmo diretorio, o shim executavel
  /// (<c>codex.cmd</c>) e um script shell homonimo SEM extensao (<c>codex</c>). O arquivo cru
  /// falha no CreateProcess do PTY (Win32 193) e nunca pode ser escolhido.
  /// </summary>
  [Fact]
  public void Resolve_Codex_ComShellScriptSemExtensaoAoLado_EscolheOCmd()
  {
    if (!OperatingSystem.IsWindows()) return;

    var dir = NewDirWith("codex", "codex.cmd");
    SetPath(dir);

    Assert.Equal(Path.Combine(dir, "codex.cmd"), Sut().Resolve("codex")!.FullPath);
  }

  [Fact]
  public void Resolve_ComCaminhoCadastradoDoUsuario_TemPrecedenciaSobrePathEAppsettings()
  {
    if (!OperatingSystem.IsWindows()) return;

    var cadastrado = NewDirWith("copilot.cmd");
    var noPath = NewDirWith("copilot.cmd");
    var noAppsettings = NewDirWith("copilot.cmd");
    SetPath(noPath);

    var userId = Guid.NewGuid();
    _sessionUser.Resolve().Returns(userId);
    _paths.GetAsync(userId, Arg.Any<CancellationToken>(), Arg.Any<Guid?>()).Returns(new[] { new ToolPathItemDto("copilot", Path.Combine(cadastrado, "copilot.cmd"), true) });

    var resolved = Sut(new() { ["copilot"] = Path.Combine(noAppsettings, "copilot.cmd") })
      .Resolve("copilot");

    Assert.Equal(Path.Combine(cadastrado, "copilot.cmd"), resolved!.FullPath);
    Assert.Equal(ECliExecutableSource.User, resolved.Source);
  }

  /// <summary>Um caminho legado gravado antes da lista fechada (o <c>copilot.bat</c> do VS Code)
  /// nao pode sequestrar a resolucao: gera erro sem consultar o PATH.</summary>
  [Fact]
  public void Resolve_ComCaminhoCadastradoInvalido_FalhaSemFallback()
  {
    if (!OperatingSystem.IsWindows()) return;

    var legado = NewDirWith("copilot.bat");
    var npmDir = NewDirWith("copilot.cmd");
    SetPath(npmDir);

    var userId = Guid.NewGuid();
    _sessionUser.Resolve().Returns(userId);
    _paths.GetAsync(userId, Arg.Any<CancellationToken>(), Arg.Any<Guid?>()).Returns(new[] { new ToolPathItemDto("copilot", Path.Combine(legado, "copilot.bat"), true) });

    var error = Assert.Throws<InvalidOperationException>(() => Sut().Resolve("copilot"));
    Assert.Contains("Nenhum fallback", error.Message);
  }

  /// <summary>Caminho cadastrado ausente impede o spawn, sem fallback.</summary>
  [Fact]
  public void Resolve_ComCaminhoCadastradoInexistente_FalhaSemFallback()
  {
    if (!OperatingSystem.IsWindows()) return;

    var npmDir = NewDirWith("codex.cmd");
    SetPath(npmDir);

    var userId = Guid.NewGuid();
    _sessionUser.Resolve().Returns(userId);
    _paths.GetAsync(userId, Arg.Any<CancellationToken>(), Arg.Any<Guid?>()).Returns(new[] { new ToolPathItemDto("codex", @"D:\maquina\antiga\codex.cmd", true) });

    Assert.Throws<InvalidOperationException>(() => Sut().Resolve("codex"));
  }

  [Fact]
  public void Resolve_ComCaminhoConfigurado_UsaOOverride()
  {
    if (!OperatingSystem.IsWindows()) return;

    var dir = NewDirWith("claude.exe");
    SetPath();

    var resolved = Sut(new() { ["claude"] = Path.Combine(dir, "claude.exe") }).Resolve("claude");

    Assert.NotNull(resolved);
    Assert.Equal(Path.Combine(dir, "claude.exe"), resolved!.FullPath);
    Assert.Equal(ECliExecutableSource.Configured, resolved.Source);
  }

  /// <summary>Configuracao vazia nao pode ser tratada como "configurado" — e o caso comum de
  /// quem so preencheu a chave sem saber o caminho.</summary>
  [Fact]
  public void Resolve_ComCaminhoConfiguradoVazio_CaiParaOPath()
  {
    var resolved = Sut(new() { ["ferramenta-inexistente-xyz"] = "  " })
      .Resolve("ferramenta-inexistente-xyz");

    Assert.Null(resolved);
  }

  [Fact]
  public void Resolve_SemConfiguracao_ProcuraNoPath()
  {
    Environment.SetEnvironmentVariable("PATH", _originalPath);
    var conhecida = OperatingSystem.IsWindows() ? "cmd" : "sh";

    var resolved = Sut().Resolve(conhecida);

    Assert.NotNull(resolved);
    Assert.Equal(ECliExecutableSource.Path, resolved!.Source);
    Assert.True(File.Exists(resolved.FullPath));
  }

  /// <summary>
  /// CLI ausente devolve null para o chamador FALHAR com mensagem propria. Devolver um palpite
  /// (ex.: o nome cru) reproduziria o fallback silencioso que esta issue elimina.
  /// </summary>
  [Fact]
  public void Resolve_QuandoNaoExisteEmLugarNenhum_RetornaNulo()
  {
    Assert.Null(Sut().Resolve("cli-que-nao-existe-em-lugar-nenhum-987"));
  }

  [Fact]
  public void Resolve_ComToolVazia_RetornaNulo()
  {
    Assert.Null(Sut().Resolve("   "));
  }

  /// <summary>Sem dono de sessao a origem do usuario e simplesmente pulada — o resolvedor
  /// continua servindo o worker e os caminhos de descoberta que rodam sem requisicao.</summary>
  [Fact]
  public void Resolve_SemDonoDeSessao_UsaDescobertaSemConfiguracaoPessoal()
  {
    if (!OperatingSystem.IsWindows()) return;

    SetPath(NewDirWith("codex.cmd"));
    _sessionUser.Resolve().Returns((Guid?)null);

    Assert.Equal(ECliExecutableSource.Path, Sut().Resolve("codex")!.Source);
    _paths.DidNotReceive().GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>(), Arg.Any<Guid?>());
  }
}
