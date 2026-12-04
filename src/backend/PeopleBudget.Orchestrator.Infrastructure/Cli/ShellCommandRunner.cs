using System.Diagnostics;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Executa comandos de shell do preflight via <c>cmd.exe /c</c> (resolve .cmd/.exe do
/// PATH e comandos compostos). Injeta o PATH aumentado com as ferramentas do usuario
/// para que o npm enxergue um node recem-instalado na mesma sessao. Le stdout/stderr
/// de forma assincrona antes do WaitForExit para nao travar por buffer cheio; mata a
/// arvore no timeout.
/// </summary>
public sealed class ShellCommandRunner : IShellCommandRunner
{
  private readonly IUserToolPaths _userToolPaths;

  public ShellCommandRunner(IUserToolPaths userToolPaths)
  {
    _userToolPaths = userToolPaths;
  }

  public async Task<ShellCommandResult> RunAsync(
    string command, TimeSpan timeout, CancellationToken ct = default)
  {
    var psi = new ProcessStartInfo("cmd.exe")
    {
      Arguments = $"/c {command}",
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
      CreateNoWindow = true
    };
    psi.Environment.TryGetValue("Path", out var currentPath);
    psi.Environment["Path"] = _userToolPaths.ComposePath(currentPath);

    using var process = new Process { StartInfo = psi };
    process.Start();

    var stdOutTask = process.StandardOutput.ReadToEndAsync(ct);
    var stdErrTask = process.StandardError.ReadToEndAsync(ct);

    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeoutCts.CancelAfter(timeout);

    try
    {
      await process.WaitForExitAsync(timeoutCts.Token);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      TryKill(process);
      return new ShellCommandResult(-1, string.Empty, $"Timeout apos {timeout.TotalSeconds:0}s.");
    }

    var stdOut = await stdOutTask;
    var stdErr = await stdErrTask;
    return new ShellCommandResult(process.ExitCode, stdOut, stdErr);
  }

  private static void TryKill(Process process)
  {
    try { process.Kill(entireProcessTree: true); }
    catch (Exception) { }
  }
}
