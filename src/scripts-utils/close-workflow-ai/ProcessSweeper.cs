using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.CloseWorkflowAi;

/// <summary>
/// Terminates the orchestrator executables that do not hold a TCP port and would
/// therefore survive a port-only shutdown: the execution worker (started by
/// start-workflow-ai and by the Desktop, it consumes the activity queue) and ma-hooks
/// (guardrail binary invoked by the AI harnesses, which may hang on a stuck HTTP call).
///
/// pb-mcp saiu da lista na RIC-253: o executavel deixou de existir, e com ele o processo
/// orfao que sobrava quando a API morria — as tools proprias agora sao atendidas dentro
/// da propria API.
///
/// The worker belongs here for the same reason it needs starting: closing only the
/// ports would leave a consumer alive on the queue, running the code of a session
/// the developer believes is over.
/// </summary>
internal static class ProcessSweeper
{
    private const int ExitWaitMilliseconds = 5000;

    /// <summary>
    /// Process names swept by default, without the .exe extension.
    /// </summary>
    public static readonly string[] DefaultNames =
        ["PeopleBudget.Orchestrator.Worker", "ma-hooks"];

    /// <summary>
    /// Kills every running instance of <paramref name="processName"/> and reports
    /// what happened to each one. Empty when nothing was running.
    /// </summary>
    /// <param name="processName">Process name without extension.</param>
    public static IReadOnlyList<ProcessTermination> Sweep(string processName)
    {
        List<ProcessTermination> terminations = [];

        Process[] processes;
        try
        {
            processes = Process.GetProcessesByName(processName);
        }
        catch (Exception exception)
        {
            return [new ProcessTermination(0, processName, false, exception.Message)];
        }

        foreach (Process process in processes)
        {
            terminations.Add(Terminate(process));
        }

        return terminations;
    }

    private static ProcessTermination Terminate(Process process)
    {
        int processId = 0;
        string processName = "desconhecido";

        try
        {
            processId = process.Id;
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
        finally
        {
            process.Dispose();
        }
    }
}
