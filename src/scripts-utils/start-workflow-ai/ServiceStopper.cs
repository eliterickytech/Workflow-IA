using System.Diagnostics;
using PeopleBudget.ScriptsUtils.CloseWorkflowAi;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Derruba um servico que esteja de pe antes da subida.
///
/// <para>Toda execucao termina com o codigo atual no ar. Ate aqui um servico com a porta ocupada
/// era "ja estava no ar" e ficava como estava: em 11/10 a API rodava desde 07/10, quatro dias e
/// uma migration atras, e o AGENTS.md do projeto seguia sem a versao nova porque so a subida da
/// API o renderiza de novo. Preservar o que esta no ar so poupa segundos e custa testar codigo
/// velho sem saber.</para>
///
/// <para>A ordem importa. Primeiro a janela que este utilitario abriu na subida anterior (leva
/// junto o <c>dotnet run</c> e o servico, e fecha a janela); depois, para o que veio de outro
/// lugar, quem escuta na porta, ou o Worker pelo nome do processo. A ponte MCP das CLIs nao entra:
/// ela roda como <c>dotnet ma-hooks.dll mcp-proxy</c> e reconecta na API nova sozinha.</para>
///
/// <para>Derrubar o Worker interrompe a execucao que ele estiver processando. E o preco de nunca
/// deixar a fila com um consumidor de codigo antigo.</para>
/// </summary>
internal static class ServiceStopper
{
    private static readonly TimeSpan PortReleaseTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Derruba o servico e devolve false quando ele continua de pe depois da tentativa.
    /// </summary>
    /// <param name="service">Servico a derrubar.</param>
    /// <param name="windows">Janelas abertas pela subida anterior.</param>
    public static bool Stop(ServiceDefinition service, LaunchedWindows windows)
    {
        using (Process? window = windows.Find(service.Key))
        {
            if (window is not null)
            {
                DateTime startedAt = window.StartTime;
                if (KillTree(window))
                    Console.WriteLine($"  {service.DisplayName}: janela da subida de {startedAt:dd/MM HH:mm} encerrada.");
                else
                    Console.Error.WriteLine($"  {service.DisplayName}: nao consegui fechar a janela da subida de {startedAt:dd/MM HH:mm}.");
            }
        }
        windows.Forget(service.Key);

        IReadOnlyList<ProcessTermination> terminations = service.Port > 0
            ? PortReleaser.Release(service.Port)
            : service.ProcessName is null ? [] : ProcessSweeper.Sweep(service.ProcessName);

        foreach (ProcessTermination termination in terminations)
        {
            if (termination.Terminated)
                Console.WriteLine($"  {service.DisplayName}: PID {termination.ProcessId} ({termination.ProcessName}) encerrado.");
            else
                Console.Error.WriteLine(
                    $"  {service.DisplayName}: falha ao encerrar PID {termination.ProcessId} ({termination.ProcessName}) - {termination.Error}");
        }

        return service.Port > 0 ? WaitUntilReleased(service.Port) : !terminations.Any(termination => !termination.Terminated);
    }

    private static bool KillTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>A porta demora um instante para soltar depois que o processo morre.</summary>
    /// <param name="port">Porta do servico.</param>
    private static bool WaitUntilReleased(int port)
    {
        DateTime deadline = DateTime.UtcNow + PortReleaseTimeout;

        while (PortProbe.IsListening(port))
        {
            if (DateTime.UtcNow >= deadline)
                return false;

            Thread.Sleep(250);
        }

        return true;
    }
}
