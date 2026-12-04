using System.Diagnostics;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Execucao de processos externos (git, dotnet) e gestao de porta local. Isola o
/// <c>subprocess</c> cross-platform de <c>validate_branches.py</c> (git) e
/// <c>ensure_tracking_api.py</c> (health + subir/matar a API). Nunca lanca.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
  public ProcResult Run(string fileName, string arguments, string? workingDir = null, int timeoutSeconds = 60)
  {
    try
    {
      var psi = new ProcessStartInfo(fileName, arguments)
      {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
      };
      if (!string.IsNullOrEmpty(workingDir)) psi.WorkingDirectory = workingDir;

      using var p = Process.Start(psi);
      if (p is null) return new ProcResult(-1, string.Empty, "falha ao iniciar processo");

      var outTask = p.StandardOutput.ReadToEndAsync();
      var errTask = p.StandardError.ReadToEndAsync();

      if (!p.WaitForExit(timeoutSeconds * 1000))
      {
        TryKill(p);
        return new ProcResult(-1, string.Empty, $"timeout apos {timeoutSeconds}s");
      }

      var stdout = outTask.GetAwaiter().GetResult();
      var stderr = errTask.GetAwaiter().GetResult();
      return new ProcResult(p.ExitCode, stdout, stderr);
    }
    catch (Exception ex)
    {
      return new ProcResult(-1, string.Empty, ex.Message);
    }
  }

  public bool StartDetached(string fileName, string arguments, string? workingDir = null)
  {
    try
    {
      var psi = new ProcessStartInfo(fileName, arguments)
      {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = false,
        RedirectStandardError = false,
      };
      if (!string.IsNullOrEmpty(workingDir)) psi.WorkingDirectory = workingDir;
      var p = Process.Start(psi);
      return p is not null;
    }
    catch (Exception)
    {
      return false;
    }
  }

  public IReadOnlyList<int> ListenersOnPort(int port)
  {
    var pids = new HashSet<int>();
    try
    {
      if (OperatingSystem.IsWindows())
      {
        var r = Run("netstat", "-ano -p TCP", timeoutSeconds: 10);
        var needle = $":{port}";
        foreach (var line in r.StdOut.Split('\n'))
        {
          if (!line.Contains(needle, StringComparison.Ordinal)) continue;
          if (!line.Contains("LISTENING", StringComparison.OrdinalIgnoreCase)) continue;
          var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
          if (parts.Length > 0 && int.TryParse(parts[^1], out var pid)) pids.Add(pid);
        }
      }
      else
      {
        var r = Run("lsof", $"-ti tcp:{port} -sTCP:LISTEN", timeoutSeconds: 10);
        foreach (var line in r.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
          if (int.TryParse(line, out var pid)) pids.Add(pid);
      }
    }
    catch (Exception) { }
    return pids.ToList();
  }

  public bool Kill(int pid)
  {
    try
    {
      using var p = Process.GetProcessById(pid);
      p.Kill(entireProcessTree: true);
      p.WaitForExit(5000);
      return true;
    }
    catch (Exception)
    {
      return false;
    }
  }

  private static void TryKill(Process p)
  {
    try { p.Kill(entireProcessTree: true); } catch (Exception) { }
  }
}
