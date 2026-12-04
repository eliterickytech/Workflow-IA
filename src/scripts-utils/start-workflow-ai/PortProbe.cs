using System.Diagnostics;
using System.Net.NetworkInformation;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Inspects local TCP ports to tell whether a service is already up.
/// </summary>
internal static class PortProbe
{
    private const int PollIntervalMilliseconds = 500;

    /// <summary>
    /// True when any socket is listening on <paramref name="port"/>.
    /// </summary>
    /// <param name="port">Local TCP port to inspect.</param>
    public static bool IsListening(int port)
    {
        foreach (System.Net.IPEndPoint endpoint in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
        {
            if (endpoint.Port == port)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Blocks until the port starts listening or the timeout elapses.
    /// </summary>
    /// <param name="port">Local TCP port to wait for.</param>
    /// <param name="timeout">Maximum time to wait.</param>
    /// <param name="isProcessAlive">Callback that reports whether the launched process is still running.</param>
    public static bool WaitUntilListening(int port, TimeSpan timeout, Func<bool> isProcessAlive)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < timeout)
        {
            if (IsListening(port))
            {
                return true;
            }

            if (!isProcessAlive())
            {
                return IsListening(port);
            }

            Thread.Sleep(PollIntervalMilliseconds);
        }

        return IsListening(port);
    }

    /// <summary>
    /// Blocks until <paramref name="url"/> answers 2xx or the timeout elapses. A listening port is
    /// not a ready service: Kestrel binds before the API answers, and the context the harness
    /// reads right after the start came back as "API fora do ar" with the port already open.
    /// </summary>
    /// <param name="url">Health endpoint of the service.</param>
    /// <param name="timeout">Maximum time to wait.</param>
    public static bool WaitUntilHealthy(string url, TimeSpan timeout)
    {
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };
        Stopwatch stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                using HttpResponseMessage response = http.GetAsync(url).GetAwaiter().GetResult();
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }
            }
            catch (Exception)
            {
            }

            Thread.Sleep(PollIntervalMilliseconds);
        }

        return false;
    }
}
