using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Describes a local service that this utility knows how to start.
/// </summary>
/// <param name="Key">Short selector accepted on the command line.</param>
/// <param name="DisplayName">Human readable name shown in the console.</param>
/// <param name="WindowTitle">Title applied to the spawned console window.</param>
/// <param name="WorkingDirectory">Directory the command runs from.</param>
/// <param name="Command">Command line executed inside the spawned window.</param>
/// <param name="Port">Local TCP port the service listens on once ready. Zero for services
/// that never open a port — readiness is then "the process is still alive".</param>
/// <param name="Url">Address printed to the user when the service is ready.</param>
/// <param name="StartupTimeout">How long to wait for the port to open.</param>
/// <param name="ProcessName">Process image name of a service without a port: how the
/// <see cref="ServiceStopper"/> finds an instance to stop and how readiness is detected.
/// Ignored when <paramref name="Port"/> is set.</param>
/// <param name="HealthPath">Endpoint that answers 2xx once the service is ready. Set, readiness
/// is that answer instead of the open port.</param>
internal sealed record ServiceDefinition(
    string Key,
    string DisplayName,
    string WindowTitle,
    string WorkingDirectory,
    string Command,
    int Port,
    string Url,
    TimeSpan StartupTimeout,
    string? ProcessName = null,
    string? HealthPath = null);

/// <summary>
/// Outcome of starting one service.
/// </summary>
/// <param name="Service">The service that was requested.</param>
/// <param name="Started">True when the service is listening at the end of the attempt.</param>
/// <param name="Error">Failure description when the launch did not succeed.</param>
internal sealed record ServiceStartResult(ServiceDefinition Service, bool Started, string? Error);

/// <summary>
/// Builds the service catalog and starts each service in its own console window.
/// </summary>
internal static class ServiceLauncher
{
    /// <summary>
    /// Builds the catalog of services for a given repository root.
    ///
    /// <para>The RAG API joined in RIC-275. The main API calls it at <c>Rag:BaseUrl</c>
    /// (<c>http://localhost:6679</c>), but nothing started it: knowledge search silently fell to the
    /// weakest step of its cascade and nobody was told why.</para>
    /// </summary>
    /// <param name="repositoryRoot">Absolute path of the repository root.</param>
    public static IReadOnlyList<ServiceDefinition> BuildCatalog(string repositoryRoot)
    {
        return
        [
            new ServiceDefinition(
                "api",
                "API (PeopleBudget.Orchestrator.API)",
                "workflow-ai API 6678",
                repositoryRoot,
                "set ASPNETCORE_ENVIRONMENT=Development && dotnet run --project src\\backend\\PeopleBudget.Orchestrator.API",
                6678,
                "http://localhost:6678",
                TimeSpan.FromMinutes(4),
                HealthPath: "/health"),
            new ServiceDefinition(
                "rag",
                "API do RAG (PeopleBudget.Orchestrator.RAG.Api)",
                "workflow-ai RAG 6679",
                repositoryRoot,
                "set ASPNETCORE_ENVIRONMENT=Development && dotnet run --project src\\backend\\PeopleBudget.Orchestrator.RAG.Api",
                6679,
                "http://localhost:6679",
                TimeSpan.FromMinutes(4),
                HealthPath: "/health"),
            new ServiceDefinition(
                "front",
                "Portal Admin (vite)",
                "workflow-ai FRONT 5173",
                Path.Combine(repositoryRoot, "src", "frontend"),
                "npm run dev",
                5173,
                "http://localhost:5173",
                TimeSpan.FromMinutes(3)),
            new ServiceDefinition(
                "worker",
                "Worker de execucao (PeopleBudget.Orchestrator.Worker)",
                "workflow-ai WORKER",
                repositoryRoot,
                "set DOTNET_ENVIRONMENT=Development && dotnet run --project src\\backend\\PeopleBudget.Orchestrator.Worker",
                0,
                "(sem porta: consome a fila de execucoes)",
                TimeSpan.FromMinutes(4),
                ProcessName: "PeopleBudget.Orchestrator.Worker"),
        ];
    }

    /// <summary>
    /// Starts a service and waits until it answers. The <see cref="ServiceStopper"/> runs first,
    /// so an instance still up here is one it could not stop: starting a second one would fight
    /// over the port, or put two consumers on the execution queue.
    /// </summary>
    /// <param name="service">Service to start.</param>
    /// <param name="windows">Where the new console window is recorded for the next stop.</param>
    public static ServiceStartResult Start(ServiceDefinition service, LaunchedWindows windows)
    {
        if (IsAlreadyRunning(service))
        {
            return new ServiceStartResult(service, false,
                "ainda ha uma instancia no ar que nao consegui derrubar; feche a janela dela e rode de novo");
        }

        if (!Directory.Exists(service.WorkingDirectory))
        {
            return new ServiceStartResult(service, false, $"diretorio nao encontrado: {service.WorkingDirectory}");
        }

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = "cmd.exe",
                Arguments = $"/k title {service.WindowTitle} && {service.Command}",
                WorkingDirectory = service.WorkingDirectory,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal,
            };

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new ServiceStartResult(service, false, "nao foi possivel criar o processo");
            }

            windows.Record(service.Key, process);

            Stopwatch elapsed = Stopwatch.StartNew();
            bool ready = service.Port > 0
                ? PortProbe.WaitUntilListening(service.Port, service.StartupTimeout, () => !process.HasExited)
                : WaitUntilProcessAppears(service);

            if (!ready)
            {
                return new ServiceStartResult(service, false, service.Port > 0
                    ? "porta nao respondeu dentro do tempo limite (veja a janela do servico)"
                    : "o processo nao apareceu dentro do tempo limite (veja a janela do servico)");
            }

            if (service.HealthPath is not null
                && !PortProbe.WaitUntilHealthy(service.Url + service.HealthPath, service.StartupTimeout - elapsed.Elapsed))
            {
                return new ServiceStartResult(service, false,
                    $"porta aberta, mas {service.HealthPath} nao respondeu dentro do tempo limite (veja a janela do servico)");
            }

            return new ServiceStartResult(service, true, null);
        }
        catch (Exception exception)
        {
            return new ServiceStartResult(service, false, exception.Message);
        }
    }

    /// <summary>
    /// True when the service is already up. Port-bound services answer through the socket;
    /// the worker has no port, so its own process image is the evidence — starting a second
    /// one would put two consumers on the same execution queue.
    /// </summary>
    /// <param name="service">Service to inspect.</param>
    private static bool IsAlreadyRunning(ServiceDefinition service)
        => service.Port > 0
            ? PortProbe.IsListening(service.Port)
            : IsProcessRunning(service.ProcessName);

    /// <summary>
    /// Waits for the spawned process image to show up, giving the build time to finish. A
    /// service without a port has no readiness signal of its own: `dotnet run` compiles first,
    /// so the image only appears after the build.
    /// </summary>
    /// <param name="service">Service being started.</param>
    private static bool WaitUntilProcessAppears(ServiceDefinition service)
    {
        DateTime deadline = DateTime.UtcNow + service.StartupTimeout;

        while (DateTime.UtcNow < deadline)
        {
            if (IsProcessRunning(service.ProcessName))
            {
                return true;
            }

            Thread.Sleep(500);
        }

        return false;
    }

    private static bool IsProcessRunning(string? processName)
        => !string.IsNullOrWhiteSpace(processName)
           && Process.GetProcessesByName(processName).Length > 0;
}
