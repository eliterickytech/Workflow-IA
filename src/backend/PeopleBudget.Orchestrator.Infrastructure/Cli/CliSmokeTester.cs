using System.Diagnostics;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Smoke test funcional de uma CLI: roda um prompt trivial headless e considera
/// FUNCIONAL quando o processo sai com 0 e produz saida nao-vazia. Os argumentos
/// headless variam por CLI (mesma familia do BuildDirectArgs do CliSessionManager).
///
/// <para>Tri-state honesto: <c>true</c> respondeu, <c>false</c> a CLI respondeu que NAO
/// (exit != 0 ou saida vazia), <c>null</c> nao deu para saber. Estouro de tempo e
/// cancelamento caem em <c>null</c> — antes o timeout devolvia <c>false</c>, ou seja, uma
/// demora virava prova de que a sessao tinha caido e apagava um status bom no banco.</para>
///
/// <para>O binario vem do <see cref="ICliExecutableResolver"/> e e lancado por CAMINHO
/// ABSOLUTO. Antes isto rodava <c>cmd.exe /c &lt;nome&gt;</c>, o que devolvia a resolucao ao
/// shell: o smoke testava um binario e o launcher usava outro — na pratica o teste do
/// usuario passava e o status gravado dizia que a CLI nao respondia.</para>
/// </summary>
public sealed class CliSmokeTester : ICliSmokeTester
{
  /// <summary>Teto de espera do smoke. Medido em 11/08/2026 na maquina do operador: o
  /// <c>copilot -p</c> leva 12s isolado e ~18s com duas execucoes concorrentes — os 25s
  /// anteriores nao davam folga nenhuma e transformavam um dia lento em "a CLI nao respondeu".</summary>
  private static readonly TimeSpan SmokeTimeout = TimeSpan.FromSeconds(90);

  private readonly ICliExecutableResolver _executables;
  private readonly IUserToolPaths _userToolPaths;

  public CliSmokeTester(ICliExecutableResolver executables, IUserToolPaths userToolPaths)
  {
    _executables = executables;
    _userToolPaths = userToolPaths;
  }

  public async Task<bool?> SmokeAsync(string cliTool, string prompt, CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(cliTool))
      return null;

    var tool = cliTool.Trim().ToLowerInvariant();
    var executable = await _executables.ResolveAsync(tool, ct);
    if (executable is null)
      return null;

    try
    {
      var psi = new ProcessStartInfo(executable.FullPath)
      {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
      };
      foreach (var argument in BuildSmokeArgs(tool, prompt)) psi.ArgumentList.Add(argument);
      psi.Environment["Path"] = _userToolPaths.ComposePath(Environment.GetEnvironmentVariable("PATH"));

      using var process = Process.Start(psi);
      if (process is null) return null;

      var stdOutTask = process.StandardOutput.ReadToEndAsync(ct);
      var stdErrTask = process.StandardError.ReadToEndAsync(ct);

      using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
      timeout.CancelAfter(SmokeTimeout);

      try
      {
        await process.WaitForExitAsync(timeout.Token);
      }
      catch (OperationCanceledException) when (!ct.IsCancellationRequested)
      {
        TryKill(process);
        return null;
      }

      var stdOut = await stdOutTask;
      await stdErrTask;
      return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(stdOut);
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>Argv headless por CLI. Mesma familia do <c>BuildSmokeArgs</c> do
  /// <c>CliSessionManager</c>, aqui sem PTY porque so interessa o exit code.</summary>
  internal static string[] BuildSmokeArgs(string cliTool, string prompt) => cliTool switch
  {
    "claude" => ["-p", prompt],
    "codex" => ["exec", prompt],
    "copilot" => ["-p", prompt, "--allow-all-tools"],
    "gemini" => ["-p", prompt],
    "kiro" => ["chat", "--v3", "--no-interactive", "--trust-workspace", prompt],
    _ => ["-p", prompt],
  };

  private static void TryKill(Process process)
  {
    try { process.Kill(entireProcessTree: true); }
    catch (Exception) { }
  }
}
