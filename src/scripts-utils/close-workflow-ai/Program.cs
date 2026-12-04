using PeopleBudget.ScriptsUtils.CloseWorkflowAi;

bool skipSweep = args.Any(argument => argument.Equals("--no-sweep", StringComparison.OrdinalIgnoreCase));
int[] ports = ParsePorts([.. args.Where(argument => !argument.StartsWith("--", StringComparison.Ordinal))]);
if (ports.Length == 0)
{
    Console.Error.WriteLine("Uso: close-workflow-ai.exe [porta ...] [--no-sweep]   (padrao: 5173 6678 6679)");
    return 2;
}

Console.WriteLine($"Fechando portas do workflow-ai: {string.Join(", ", ports)}");

bool hasFailure = false;

foreach (int port in ports)
{
    IReadOnlyList<ProcessTermination> terminations = PortReleaser.Release(port);

    if (terminations.Count == 0)
    {
        Console.WriteLine($"  porta {port}: nenhum processo escutando");
        continue;
    }

    foreach (ProcessTermination termination in terminations)
    {
        if (termination.Terminated)
        {
            Console.WriteLine($"  porta {port}: PID {termination.ProcessId} ({termination.ProcessName}) encerrado");
        }
        else
        {
            hasFailure = true;
            Console.Error.WriteLine($"  porta {port}: falha ao encerrar PID {termination.ProcessId} ({termination.ProcessName}) - {termination.Error}");
        }
    }
}

if (skipSweep)
{
    Console.WriteLine("Varredura de worker/ma-hooks pulada (--no-sweep).");
}
else
{
    Console.WriteLine($"Encerrando executaveis sem porta: {string.Join(", ", ProcessSweeper.DefaultNames)}");

    foreach (string processName in ProcessSweeper.DefaultNames)
    {
        IReadOnlyList<ProcessTermination> terminations = ProcessSweeper.Sweep(processName);

        if (terminations.Count == 0)
        {
            Console.WriteLine($"  {processName}: nenhum processo em execucao");
            continue;
        }

        foreach (ProcessTermination termination in terminations)
        {
            if (termination.Terminated)
            {
                Console.WriteLine($"  {processName}: PID {termination.ProcessId} encerrado");
            }
            else
            {
                hasFailure = true;
                Console.Error.WriteLine($"  {processName}: falha ao encerrar PID {termination.ProcessId} - {termination.Error}");
            }
        }
    }
}

Console.WriteLine(hasFailure ? "Concluido com falhas." : "Concluido.");
return hasFailure ? 1 : 0;

static int[] ParsePorts(string[] arguments)
{
    if (arguments.Length == 0)
    {
        return [5173, 6678, 6679];
    }

    List<int> ports = [];
    foreach (string argument in arguments)
    {
        if (int.TryParse(argument, out int port) && port is > 0 and <= 65535)
        {
            ports.Add(port);
        }
    }

    return [.. ports];
}
