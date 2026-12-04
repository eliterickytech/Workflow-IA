using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace PeopleBudget.Orchestrator.Desktop;

internal static class Program
{
  // Entry point custom: [STAThread] e obrigatorio pro WPF. O backend agora
  // roda como PROCESSO SEPARADO (sidecar), carregado de backend/build/. O
  // bootstrap acontece dentro de MainWindow.Loaded — assim a UI ja existe e
  // podemos reportar cada passo no splash.
  [STAThread]
  public static int Main(string[] _)
  {
    // Cria o Job Object ANTES de qualquer coisa. Se este processo (o shell
    // desktop) morrer por qualquer motivo — inclusive crash — o Windows mata
    // o backend automaticamente. Sem processo orfao segurando a porta 6678.
    JobObject.Init();

    var app = new App();
    app.InitializeComponent();
    app.Run();

    // Janela fechou: encerra o backend sidecar (best-effort; o Job Object ja
    // garante o kill mesmo se isto falhar).
    ApiLifetime.KillBackend();
    return 0;
  }
}

/// <summary>Sobe o backend como processo separado (sidecar) a partir de
/// backend/build/ e reporta o progresso pra UI (splash).</summary>
internal static class ApiBootstrap
{
  private const int ApiPort = 6678;

  public static async Task<bool> BootstrapAsync(Action<string> reportStatus)
  {
    var logFile = SetupLogFile();
    reportStatus("Verificando se o servico ja esta ativo...");
    var pids = GetPidsListeningOn(ApiPort)
      .Where(pid => pid != Environment.ProcessId)
      .ToList();

    if (pids.Count > 0)
    {
      foreach (var pid in pids)
      {
        try
        {
          var proc = Process.GetProcessById(pid);
          reportStatus($"Encerrando processo anterior (PID {pid} · {proc.ProcessName})...");
          Log(logFile, $"Matando PID {pid} ({proc.ProcessName}) que segurava a {ApiPort}.");
          proc.Kill(entireProcessTree: true);
          proc.WaitForExit(3000);
        }
        catch (ArgumentException) { /* processo ja morreu */ }
        catch (Exception ex) { Log(logFile, $"Falha ao matar PID {pid}: {ex.Message}"); }
      }

      reportStatus("Aguardando liberacao da porta 6678...");
      for (var i = 0; i < 40; i++)
      {
        if (IsPortFree(ApiPort)) break;
        await Task.Delay(250);
      }
    }
    else
    {
      reportStatus("Porta 6678 livre.");
    }

    reportStatus("Iniciando a API local...");
    if (!StartBackendSidecar(logFile))
    {
      reportStatus("Backend nao encontrado em backend/build. Veja o log em LocalAppData.");
      return false;
    }

    reportStatus("Aguardando a API responder...");
    var ok = await ApiLifetime.WaitForApiAsync();
    if (!ok)
    {
      reportStatus("A API nao respondeu em 20s. Veja desktop log em LocalAppData.");
      return false;
    }

    reportStatus("API pronta.");
    reportStatus("Iniciando o worker de execucao...");
    if (!StartWorkerSidecar(logFile))
      reportStatus("Worker nao iniciou: as atividades ficarao na fila. Veja o log em LocalAppData.");

    return true;
  }

  /// <summary>Sobe backend/worker/PeopleBudget.Orchestrator.Worker.exe como processo
  /// filho, amarrado ao mesmo Job Object da API.
  ///
  /// Desde a RIC-119 a API apenas ENFILEIRA — sem este processo o pacote sobe inteiro,
  /// o Portal navega e nenhuma atividade sai da fila. Falhar aqui NAO aborta o
  /// bootstrap (o Portal continua util), mas o aviso vai para o splash: em silencio,
  /// isto vira "a atividade nao executa" sem nenhuma pista do motivo.
  ///
  /// Ambiente Development pela chave DOTNET_ (Generic Host, nao ASPNETCORE_): em
  /// Production a connection string do Mongo vem vazia e o processo morre na
  /// inicializacao — mesmo motivo documentado no sidecar da API.</summary>
  private static bool StartWorkerSidecar(string logFile)
  {
    var exeDir = AppContext.BaseDirectory;
    var workerDir = Path.Combine(exeDir, "backend", "worker");
    var workerExe = Path.Combine(workerDir, "PeopleBudget.Orchestrator.Worker.exe");

    Log(logFile, $"Worker exe = {workerExe} (existe? {File.Exists(workerExe)})");

    if (!File.Exists(workerExe))
    {
      Log(logFile, "ERRO: backend/worker/PeopleBudget.Orchestrator.Worker.exe nao encontrado.");
      return false;
    }

    KillStrayWorkers(logFile);

    var psi = new ProcessStartInfo
    {
      FileName = workerExe,
      WorkingDirectory = workerDir,
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    psi.Environment["PEOPLEBUDGET_BUNDLED"] = "true";
    psi.Environment["DOTNET_ENVIRONMENT"] = "Development";

    var workerLog = Path.Combine(Path.GetDirectoryName(logFile)!, "worker-" + Path.GetFileName(logFile));
    var workerOut = new StreamWriter(workerLog, append: true) { AutoFlush = true };
    void WriteWorker(string? line) { if (line == null) return; try { workerOut.WriteLine(line); } catch { } }

    var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
    proc.OutputDataReceived += (_, ev) => WriteWorker(ev.Data);
    proc.ErrorDataReceived += (_, ev) => WriteWorker(ev.Data);
    proc.Exited += (_, _) =>
    {
      Log(logFile, $"Worker saiu (rc={(proc.HasExited ? proc.ExitCode : -1)})");
      try { workerOut.Dispose(); } catch { }
    };

    try
    {
      proc.Start();
      proc.BeginOutputReadLine();
      proc.BeginErrorReadLine();
    }
    catch (Exception ex)
    {
      Log(logFile, $"Falha ao iniciar o worker: {ex}");
      return false;
    }

    JobObject.Assign(proc);
    ApiLifetime.WorkerProcess = proc;
    Log(logFile, $"Worker iniciado PID {proc.Id}");
    return true;
  }

  /// <summary>Encerra worker preexistente, como se faz com quem segura a 6678. Um
  /// worker de outra sessao roda codigo antigo, esta fora do Job Object (sobreviveria
  /// ao fechamento desta janela) e disputaria a mesma fila com o nosso.</summary>
  private static void KillStrayWorkers(string logFile)
  {
    Process[] running;
    try
    {
      running = Process.GetProcessesByName("PeopleBudget.Orchestrator.Worker");
    }
    catch (Exception ex)
    {
      Log(logFile, $"Nao foi possivel listar workers em execucao: {ex.Message}");
      return;
    }

    foreach (var proc in running)
    {
      try
      {
        if (proc.Id == Environment.ProcessId) continue;
        Log(logFile, $"Encerrando worker anterior PID {proc.Id}.");
        proc.Kill(entireProcessTree: true);
        proc.WaitForExit(3000);
      }
      catch (Exception ex)
      {
        Log(logFile, $"Falha ao encerrar worker PID {proc.Id}: {ex.Message}");
      }
      finally
      {
        proc.Dispose();
      }
    }
  }

  /// <summary>Sobe backend/build/PeopleBudget.Orchestrator.API.exe como
  /// processo filho, com o Portal (frontend/wwwroot) servido por ele.</summary>
  private static bool StartBackendSidecar(string logFile)
  {
    // AppContext.BaseDirectory funciona tambem em publish single-file
    // (Assembly.Location vem vazio nesse cenario).
    var exeDir = AppContext.BaseDirectory;
    var backendDir = Path.Combine(exeDir, "backend", "build");
    var backendExe = Path.Combine(backendDir, "PeopleBudget.Orchestrator.API.exe");
    var wwwroot = Path.Combine(exeDir, "frontend", "wwwroot");

    Log(logFile, $"Backend exe = {backendExe} (existe? {File.Exists(backendExe)})");
    Log(logFile, $"PEOPLEBUDGET_WWWROOT = {wwwroot} (existe? {Directory.Exists(wwwroot)})");

    if (!File.Exists(backendExe))
    {
      Log(logFile, "ERRO: backend/build/PeopleBudget.Orchestrator.API.exe nao encontrado.");
      return false;
    }

    var psi = new ProcessStartInfo
    {
      FileName = backendExe,
      WorkingDirectory = backendDir,
      UseShellExecute = false,
      CreateNoWindow = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    psi.Environment["PEOPLEBUDGET_BUNDLED"] = "true";
    psi.Environment["PEOPLEBUDGET_WWWROOT"] = wwwroot;
    psi.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{ApiPort}";
    // Development: a API le a connection string do Mongo via user-secrets em
    // dev. Em Production ela cai numa connection string vazia e crasha na
    // inicializacao. Mantido igual ao comportamento anterior (in-process).
    psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

    // Serilog Console do backend vai pra um arquivo separado ao lado do log
    // do desktop.
    var apiLog = Path.Combine(Path.GetDirectoryName(logFile)!, "api-" + Path.GetFileName(logFile));
    var apiOut = new StreamWriter(apiLog, append: true) { AutoFlush = true };
    void WriteApi(string? line) { if (line == null) return; try { apiOut.WriteLine(line); } catch { } }

    var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
    proc.OutputDataReceived += (_, ev) => WriteApi(ev.Data);
    proc.ErrorDataReceived += (_, ev) => WriteApi(ev.Data);
    proc.Exited += (_, _) =>
    {
      Log(logFile, $"Backend saiu (rc={(proc.HasExited ? proc.ExitCode : -1)})");
      try { apiOut.Dispose(); } catch { }
    };

    try
    {
      proc.Start();
      proc.BeginOutputReadLine();
      proc.BeginErrorReadLine();
    }
    catch (Exception ex)
    {
      Log(logFile, $"Falha ao iniciar o backend: {ex}");
      return false;
    }

    // Amarra o filho ao Job Object: morre junto com o desktop.
    JobObject.Assign(proc);
    ApiLifetime.BackendProcess = proc;
    Log(logFile, $"Backend iniciado PID {proc.Id}");
    return true;
  }

  private static string SetupLogFile()
  {
    var logDir = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
      "PeopleBudget", "Orchestrator", "Logs");
    Directory.CreateDirectory(logDir);
    var file = Path.Combine(logDir, $"desktop-{DateTime.Now:yyyy-MM-dd-HHmmss}.log");
    ApiLifetime.LogFile = file;
    Log(file, $"=== Bootstrap iniciado · PID {Environment.ProcessId} ===");
    return file;
  }

  private static void Log(string file, string msg)
  {
    var line = $"[{DateTime.Now:HH:mm:ss.fff}] {msg}{Environment.NewLine}";
    try { File.AppendAllText(file, line); } catch { /* ignore */ }
  }

  private static bool IsPortFree(int port)
  {
    try
    {
      var l = new TcpListener(IPAddress.Loopback, port);
      l.Start();
      l.Stop();
      return true;
    }
    catch (SocketException) { return false; }
  }

  private static IEnumerable<int> GetPidsListeningOn(int port)
  {
    var pids = new HashSet<int>();
    try
    {
      var psi = new ProcessStartInfo("netstat", "-ano")
      {
        RedirectStandardOutput = true,
        UseShellExecute = false,
        CreateNoWindow = true,
      };
      using var proc = Process.Start(psi)!;
      string? line;
      while ((line = proc.StandardOutput.ReadLine()) != null)
      {
        if (!line.Contains("LISTENING")) continue;
        if (!line.Contains($":{port} ") && !line.Contains($":{port}\t")) continue;
        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5) continue;
        if (int.TryParse(parts[^1], out var pid)) pids.Add(pid);
      }
      proc.WaitForExit();
    }
    catch { /* netstat indisponivel */ }
    return pids;
  }
}

/// <summary>Estado compartilhado entre Program/Bootstrap e MainWindow.
/// Fechar a janela encerra o backend sidecar.</summary>
internal static class ApiLifetime
{
  public static Process? BackendProcess { get; set; }

  /// <summary>Worker de execucao (sidecar). Sem porta propria, entao o Job Object e o
  /// kill explicito sao as unicas garantias de que ele nao sobrevive a janela.</summary>
  public static Process? WorkerProcess { get; set; }

  public static string? LogFile { get; set; }
  public const string ApiBaseUrl = "http://127.0.0.1:6678";

  /// <summary>Encerra backend e worker (arvore inteira). Idempotente.</summary>
  public static void KillBackend()
  {
    Kill(WorkerProcess);
    Kill(BackendProcess);
  }

  /// <summary>Mata um sidecar ja iniciado. Excecao aqui significa processo ja morto
  /// ou sem acesso — nos dois casos nao ha o que fazer, e o Job Object cobre.</summary>
  private static void Kill(Process? process)
  {
    try
    {
      if (process != null && !process.HasExited)
      {
        process.Kill(entireProcessTree: true);
        process.WaitForExit(3000);
      }
    }
    catch (Exception)
    {
    }
  }

  public static async Task<bool> WaitForApiAsync(CancellationToken ct = default)
  {
    using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(800) };
    for (int i = 0; i < 40; i++)
    {
      if (ct.IsCancellationRequested) return false;
      try
      {
        var resp = await http.GetAsync($"{ApiBaseUrl}/health", ct);
        if (resp.IsSuccessStatusCode) return true;
      }
      catch { /* ainda subindo */ }
      await Task.Delay(500, ct);
    }
    return false;
  }
}

/// <summary>Job Object do Windows: qualquer processo associado morre quando o
/// handle do job fecha — o que acontece quando ESTE processo termina (mesmo em
/// crash). Garante zero backend orfao segurando a porta.</summary>
internal static class JobObject
{
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
  private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

  [DllImport("kernel32.dll")]
  private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, IntPtr lpInfo, uint cbInfo);

  [DllImport("kernel32.dll", SetLastError = true)]
  private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

  private const int JobObjectExtendedLimitInformation = 9;
  private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

  [StructLayout(LayoutKind.Sequential)]
  private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
  {
    public long PerProcessUserTimeLimit;
    public long PerJobUserTimeLimit;
    public uint LimitFlags;
    public UIntPtr MinimumWorkingSetSize;
    public UIntPtr MaximumWorkingSetSize;
    public uint ActiveProcessLimit;
    public UIntPtr Affinity;
    public uint PriorityClass;
    public uint SchedulingClass;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct IO_COUNTERS
  {
    public ulong ReadOperationCount;
    public ulong WriteOperationCount;
    public ulong OtherOperationCount;
    public ulong ReadTransferCount;
    public ulong WriteTransferCount;
    public ulong OtherTransferCount;
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
  {
    public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
    public IO_COUNTERS IoInfo;
    public UIntPtr ProcessMemoryLimit;
    public UIntPtr JobMemoryLimit;
    public UIntPtr PeakProcessMemoryUsed;
    public UIntPtr PeakJobMemoryUsed;
  }

  private static IntPtr _handle = IntPtr.Zero;

  public static void Init()
  {
    if (_handle != IntPtr.Zero) return;
    _handle = CreateJobObject(IntPtr.Zero, null);
    if (_handle == IntPtr.Zero) return;

    var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
      BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
      {
        LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE,
      },
    };

    var length = Marshal.SizeOf(info);
    var ptr = Marshal.AllocHGlobal(length);
    try
    {
      Marshal.StructureToPtr(info, ptr, false);
      SetInformationJobObject(_handle, JobObjectExtendedLimitInformation, ptr, (uint)length);
    }
    finally { Marshal.FreeHGlobal(ptr); }
  }

  public static void Assign(Process proc)
  {
    if (_handle == IntPtr.Zero) Init();
    if (_handle == IntPtr.Zero) return;
    try { AssignProcessToJobObject(_handle, proc.Handle); }
    catch { /* nested job nao suportado / sem acesso — o kill explicito cobre */ }
  }
}
