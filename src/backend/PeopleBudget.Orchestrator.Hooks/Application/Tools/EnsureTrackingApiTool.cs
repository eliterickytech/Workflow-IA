using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Garante que a API de tracking responde antes do workflow (porta do
/// <c>ensure_tracking_api.py</c>). Em <c>local</c>, sobe a API (<c>dotnet run</c>)
/// se o health falhar, matando processo zumbi na porta antes. Emite
/// <c>TRACKING_BASE_URL/ENV/STATUS</c>. Exit: 0 respondendo, 1 nao respondeu,
/// 2 config.
/// </summary>
public sealed class EnsureTrackingApiTool(
  TrackingConfig config,
  IApiClient api,
  IProcessRunner process,
  IClock clock,
  IProjectPaths paths) : ITool
{
  public string Name => "ensure_tracking_api";

  public int Run(IReadOnlyList<string> argv)
  {
    var baseUrl = config.BaseUrl;
    var env = config.Environment;
    var healthPath = config.Api.HealthPath;

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine("  Ensure Tracking API");
    Console.WriteLine($"  Environment: {env}");
    Console.WriteLine($"  Base URL:    {baseUrl}");
    Console.WriteLine($"  Health:      {baseUrl}{healthPath}");
    Console.WriteLine(bar);
    Console.WriteLine();

    if (HealthOk(healthPath))
    {
      Console.WriteLine("  [OK] API ja esta respondendo.");
      return Emit(baseUrl, env, "ready", ToolExit.Ok);
    }

    Console.WriteLine("  [INFO] API nao respondeu na verificacao inicial.");

    if (!string.Equals(env, "local", StringComparison.OrdinalIgnoreCase))
    {
      Console.WriteLine($"  [FAIL] Environment '{env}' nao suporta auto-start. "
        + "Sysadmin/devops precisa subir a API manualmente.");
      return Emit(baseUrl, env, "unreachable", ToolExit.Fail);
    }

    if (!config.Api.LocalAutoStart)
    {
      Console.WriteLine("  [FAIL] local_auto_start=false na configuracao da API. Subir API manualmente.");
      return ToolExit.Fail;
    }

    var startCmd = config.Api.StartCommand;
    if (string.IsNullOrWhiteSpace(startCmd))
    {
      Console.WriteLine("  [ERRO] api.start_command ausente na configuracao da API");
      return ToolExit.Usage;
    }

    var port = PortFromUrl(baseUrl);
    if (port is { } p && !FreePortIfBusy(p))
    {
      Console.WriteLine($"  [FAIL] porta {p} permanece ocupada. Abortar.");
      return ToolExit.Fail;
    }

    if (!StartApiLocal(startCmd!))
    {
      Console.WriteLine("  [FAIL] nao foi possivel subir a API local.");
      return ToolExit.Fail;
    }

    var timeout = config.Api.StartupTimeoutSeconds;
    Console.WriteLine($"  [INFO] aguardando ate {timeout}s pela API responder...");

    if (WaitForApi(healthPath, timeout))
    {
      Console.WriteLine("  [OK] API subiu e esta respondendo.");
      return Emit(baseUrl, env, "ready", ToolExit.Ok);
    }

    Console.WriteLine($"  [FAIL] API nao respondeu apos {timeout}s. "
      + "Verificar log do dotnet ou subir manualmente.");
    return Emit(baseUrl, env, "startup_timeout", ToolExit.Fail);
  }

  private bool HealthOk(string healthPath)
    => api.Send("GET", healthPath, auth: false, timeoutSeconds: 3).Ok;

  private static int Emit(string baseUrl, string env, string status, int exit)
  {
    Console.WriteLine();
    Console.WriteLine($"TRACKING_BASE_URL={baseUrl}");
    Console.WriteLine($"TRACKING_ENV={env}");
    Console.WriteLine($"TRACKING_STATUS={status}");
    return exit;
  }

  private static int? PortFromUrl(string url)
  {
    try
    {
      var uri = new Uri(url);
      return uri.Port > 0 ? uri.Port : null;
    }
    catch (Exception) { return null; }
  }

  private bool FreePortIfBusy(int port)
  {
    var pids = process.ListenersOnPort(port);
    if (pids.Count == 0) return true;

    Console.WriteLine($"  [WARN] porta {port} ocupada por PID(s): {string.Join(",", pids)}. Matando para liberar...");
    foreach (var pid in pids)
      Console.WriteLine(process.Kill(pid) ? $"  [OK] PID {pid} morto." : $"  [FAIL] nao consegui matar PID {pid}.");

    var deadline = clock.UtcNow.AddSeconds(5);
    while (clock.UtcNow < deadline)
    {
      if (process.ListenersOnPort(port).Count == 0) return true;
      clock.Sleep(TimeSpan.FromMilliseconds(500));
    }

    var remaining = process.ListenersOnPort(port);
    if (remaining.Count > 0)
    {
      Console.WriteLine($"  [FAIL] porta {port} ainda ocupada por: {string.Join(",", remaining)}");
      return false;
    }
    return true;
  }

  private bool StartApiLocal(string startCmd)
  {
    Console.WriteLine($"  [INFO] subindo API local: {startCmd}");
    var (shell, shellArgs) = OperatingSystem.IsWindows()
      ? ("cmd.exe", $"/c {startCmd}")
      : ("/bin/sh", $"-c \"{startCmd}\"");
    return process.StartDetached(shell, shellArgs, paths.Root);
  }

  private bool WaitForApi(string healthPath, int timeoutSeconds)
  {
    var deadline = clock.UtcNow.AddSeconds(timeoutSeconds);
    var attempt = 0;
    while (clock.UtcNow < deadline)
    {
      attempt++;
      if (HealthOk(healthPath)) return true;
      clock.Sleep(TimeSpan.FromSeconds(2));
      if (attempt % 3 == 0)
      {
        var remaining = (int)(deadline - clock.UtcNow).TotalSeconds;
        Console.WriteLine($"  [INFO] aguardando API... {remaining}s restantes");
      }
    }
    return false;
  }
}
