using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.CloseWorkflowAi;

/// <summary>
/// Outcome of terminating a single process that was holding a port.
/// </summary>
/// <param name="ProcessId">Identifier of the process found on the port.</param>
/// <param name="ProcessName">Friendly name of the process, when resolvable.</param>
/// <param name="Terminated">True when the process is no longer running.</param>
/// <param name="Error">Failure description when termination did not succeed.</param>
internal sealed record ProcessTermination(int ProcessId, string ProcessName, bool Terminated, string? Error);

/// <summary>
/// Terminates every process listening on a local TCP port.
/// </summary>
internal static class PortReleaser
{
    private const int ExitWaitMilliseconds = 5000;

    /// <summary>
    /// Kills all listeners bound to <paramref name="port"/> and reports what happened to each one.
    /// </summary>
    /// <param name="port">Local TCP port to release.</param>
    public static IReadOnlyList<ProcessTermination> Release(int port)
    {
        List<ProcessTermination> terminations = [];

        foreach (int processId in TcpTable.FindListeningProcessIds(port))
        {
            terminations.Add(Terminate(processId));
        }

        return terminations;
    }

    private static ProcessTermination Terminate(int processId)
    {
        string processName = "desconhecido";

        try
        {
            using Process process = Process.GetProcessById(processId);
            processName = process.ProcessName;
            process.Kill(entireProcessTree: true);
            process.WaitForExit(ExitWaitMilliseconds);
            return new ProcessTermination(processId, processName, process.HasExited, null);
        }
        catch (ArgumentException)
        {
            return new ProcessTermination(processId, processName, true, null);
        }
        catch (InvalidOperationException)
        {
            return new ProcessTermination(processId, processName, true, null);
        }
        catch (Exception exception)
        {
            return new ProcessTermination(processId, processName, false, exception.Message);
        }
    }
}
