using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Runs <c>ma-hooks sync-workspace</c> once the API is up, so the guardrails know where
/// the default subproject lives on this machine (RIC-219).
///
/// This is the one moment where the repository root can be learned from the server:
/// there is a token, the API is answering, and we are on the user's machine. From here
/// on the hooks read only the local file, which is what lets them run offline.
/// Never fatal: a machine without a registered path still starts normally.
///
/// <para>RIC-275: ma-hooks became a framework-dependent <c>.dll</c> in RIC-261, and this class kept
/// handing the <c>.dll</c> to the OS as if it were an executable. The start failed on every run and
/// the sync never happened. A <c>.dll</c> runs through <c>dotnet</c>, the same way every harness
/// invokes it.</para>
/// </summary>
internal static class WorkspaceMaterializer
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public static void Run(string repositoryRoot)
    {
        string hooksDll = Path.Combine(repositoryRoot, ".ai", "hooks", "bin", "ma-hooks.dll");
        if (!File.Exists(hooksDll))
        {
            Console.WriteLine("  Workspace: ma-hooks nao publicado; caminho do subprojeto padrao nao materializado.");
            return;
        }

        try
        {
            ProcessStartInfo startInfo = BuildStartInfo(repositoryRoot, hooksDll);

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                Console.WriteLine("  Workspace: nao foi possivel iniciar o ma-hooks.");
                return;
            }

            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit((int)Timeout.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                Console.WriteLine("  Workspace: tempo limite excedido ao sincronizar.");
                return;
            }

            string text = string.Concat(output.Result, errors.Result).Trim();
            Console.WriteLine(string.IsNullOrWhiteSpace(text)
                ? "  Workspace: sincronizado."
                : $"  {text}");
        }
        catch (Exception exception)
        {
            Console.WriteLine($"  Workspace: falha ao sincronizar - {exception.Message}");
        }
    }

    /// <summary>
    /// <c>dotnet ma-hooks.dll sync-workspace</c>, run from the repository root.
    /// </summary>
    /// <param name="repositoryRoot">Repository root, also the working directory.</param>
    /// <param name="hooksDll">Absolute path of the published ma-hooks.dll.</param>
    internal static ProcessStartInfo BuildStartInfo(string repositoryRoot, string hooksDll)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "dotnet",
            WorkingDirectory = repositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add(hooksDll);
        startInfo.ArgumentList.Add("sync-workspace");
        return startInfo;
    }
}
