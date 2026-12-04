using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Decision about republishing this utility itself.
/// </summary>
/// <param name="Needed">True when the sources are newer than the running executable.</param>
/// <param name="ExecutablePath">Executable currently running, when it could be located.</param>
/// <param name="ExecutableWrittenAt">Timestamp of the running executable.</param>
/// <param name="NewestSourceWrittenAt">Timestamp of the newest source file.</param>
internal sealed record SelfUpdateDecision(
    bool Needed,
    string? ExecutablePath,
    DateTime? ExecutableWrittenAt,
    DateTime? NewestSourceWrittenAt);

/// <summary>
/// Keeps start-workflow-ai.exe itself current.
///
/// <para>The utility exists so no stale binary keeps running old behaviour — it republishes
/// ma-hooks on every start. But it never applied that rule to ITSELF: the
/// executable is built by hand and gitignored, so it silently rots. On 03/08 the one in use
/// was from 29/07, missing the worker in the service catalog — the operator started
/// "everything" and the queue stayed unattended, with nothing on screen saying why.</para>
///
/// <para>The swap can NOT happen while this process runs. This utility is published as a
/// self-contained single-file bundle: every assembly lives inside the .exe and the runtime
/// reads each one lazily, reopening the executable BY PATH at a recorded offset. Renaming the
/// running file and copying a new build over the old path (which is what this class used to do)
/// leaves the process pointing at a different bundle, where those offsets mean nothing — on
/// 04/08 the first assembly not yet loaded, System.Net.Primitives, blew up as FileNotFoundException
/// inside PortProbe, right after the "atualizado" message claimed success.</para>
///
/// <para>So the swap is handed to a detached copy of the FRESH build, started from bin\publish
/// with <see cref="InstallOverSwitch"/>: it waits for this process to exit and only then does
/// rename-then-copy. The running executable is never touched, and the next run already uses the
/// new build.</para>
/// </summary>
internal static class SelfUpdater
{
    private const string ProjectFolder = "start-workflow-ai";

    /// <summary>The stop code is compiled in by link from the close-workflow-ai folder, so its
    /// sources count as this utility's sources too.</summary>
    private const string LinkedSourceFolder = "close-workflow-ai";

    private const string ExecutableName = "start-workflow-ai.exe";
    private const string SupersededSuffix = ".superseded";

    /// <summary>Puts this utility in install mode, replacing the executable at the given path.</summary>
    public const string InstallOverSwitch = "--install-over=";

    /// <summary>Identifies the process the install mode must outlive before touching the target.</summary>
    public const string AfterProcessSwitch = "--after-process=";

    private static readonly TimeSpan ParentExitTimeout = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan InstallRetryWindow = TimeSpan.FromSeconds(30);
    private const int InstallRetryIntervalMilliseconds = 500;

    /// <summary>Absolute path of this utility's project folder.</summary>
    /// <param name="repositoryRoot">Absolute path of the repository root.</param>
    public static string ProjectPath(string repositoryRoot)
        => Path.Combine(repositoryRoot, "src", "scripts-utils", ProjectFolder);

    /// <summary>
    /// Decides whether the running executable is older than its own sources. Pure except for
    /// reading timestamps; never throws.
    /// </summary>
    /// <param name="repositoryRoot">Absolute path of the repository root.</param>
    /// <param name="executablePath">Executable currently running.</param>
    public static SelfUpdateDecision Decide(string repositoryRoot, string? executablePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
            {
                return new SelfUpdateDecision(false, executablePath, null, null);
            }

            DateTime executableWrittenAt = File.GetLastWriteTime(executablePath);
            DateTime? newestSource = Newest(
                NewestSourceTimestamp(ProjectPath(repositoryRoot)),
                NewestSourceTimestamp(Path.Combine(repositoryRoot, "src", "scripts-utils", LinkedSourceFolder)));

            return new SelfUpdateDecision(
                newestSource is not null && newestSource > executableWrittenAt,
                executablePath,
                executableWrittenAt,
                newestSource);
        }
        catch (Exception)
        {
            return new SelfUpdateDecision(false, executablePath, null, null);
        }
    }

    /// <summary>
    /// Republishes this utility and schedules the swap for after this process ends.
    /// Returns the error description, or null on success. Never throws: failing to update
    /// itself must not stop the services from starting.
    /// </summary>
    /// <param name="repositoryRoot">Absolute path of the repository root.</param>
    /// <param name="executablePath">Executable currently running, to be replaced.</param>
    public static string? Republish(string repositoryRoot, string executablePath)
    {
        string projectPath = ProjectPath(repositoryRoot);
        string publishFolder = Path.Combine(projectPath, "bin", "publish");

        ArtifactDefinition definition = new(
            "self",
            "Utilitario de inicializacao (start-workflow-ai)",
            "dotnet",
            ["publish", projectPath, "-c", "Release", "-o", publishFolder],
            Path.Combine(publishFolder, ExecutableName),
            null);

        ArtifactPublishResult result = ArtifactPublisher.Publish(definition, projectPath);
        if (!result.Published)
        {
            return result.Error;
        }

        return ScheduleInstall(definition.ExpectedOutput, executablePath);
    }

    /// <summary>
    /// Hands the swap to a detached instance of the fresh build, which waits for this process to
    /// exit before replacing the executable. Skips it when both are the same file — running
    /// straight from bin\publish needs no copy.
    /// </summary>
    /// <param name="freshBuild">Executable just produced in bin\publish.</param>
    /// <param name="executablePath">Executable currently running, to be replaced later.</param>
    private static string? ScheduleInstall(string freshBuild, string executablePath)
    {
        try
        {
            if (IsSamePath(freshBuild, executablePath))
            {
                return null;
            }

            ProcessStartInfo startInfo = new()
            {
                FileName = freshBuild,
                WorkingDirectory = Path.GetDirectoryName(freshBuild) ?? Directory.GetCurrentDirectory(),
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };

            startInfo.ArgumentList.Add(InstallOverSwitch + executablePath);
            startInfo.ArgumentList.Add(AfterProcessSwitch + Environment.ProcessId);

            using Process? installer = Process.Start(startInfo);

            return installer is null ? "nao foi possivel iniciar a troca do executavel" : null;
        }
        catch (Exception exception)
        {
            return exception.Message;
        }
    }

    /// <summary>
    /// Install mode: waits for the process that asked for the update to exit, then puts this
    /// running build in the place of the old executable. Returns the process exit code.
    /// </summary>
    /// <param name="targetPath">Executable to be replaced.</param>
    /// <param name="afterProcessId">Process this install must outlive; zero when unknown.</param>
    public static int InstallOver(string targetPath, int afterProcessId)
    {
        if (afterProcessId > 0)
        {
            WaitForProcessExit(afterProcessId);
        }

        string? source = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source) || IsSamePath(source, targetPath))
        {
            return 1;
        }

        Stopwatch stopwatch = Stopwatch.StartNew();

        while (true)
        {
            if (TryInstall(source, targetPath))
            {
                return 0;
            }

            if (stopwatch.Elapsed >= InstallRetryWindow)
            {
                return 1;
            }

            Thread.Sleep(InstallRetryIntervalMilliseconds);
        }
    }

    /// <summary>
    /// Rename-then-copy: Windows refuses to overwrite an executable in use but still allows
    /// renaming it, so the old file steps aside and the fresh build takes its place.
    /// </summary>
    private static bool TryInstall(string source, string targetPath)
    {
        string superseded = targetPath + SupersededSuffix;

        try
        {
            TryDelete(superseded);

            if (File.Exists(targetPath))
            {
                File.Move(targetPath, superseded);
            }

            File.Copy(source, targetPath, overwrite: true);
            TryDelete(superseded);

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Blocks until the given process ends, or until the timeout elapses.</summary>
    private static void WaitForProcessExit(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            process.WaitForExit((int)ParentExitTimeout.TotalMilliseconds);
        }
        catch (Exception)
        {
        }
    }

    private static bool IsSamePath(string left, string right)
        => string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>Newest write timestamp among the project's sources.</summary>
    private static DateTime? NewestSourceTimestamp(string projectPath)
    {
        if (!Directory.Exists(projectPath))
        {
            return null;
        }

        DateTime? newest = null;

        foreach (string file in Directory.EnumerateFiles(projectPath, "*.*", SearchOption.TopDirectoryOnly))
        {
            string extension = Path.GetExtension(file);
            bool isSource = extension.Equals(".cs", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase);

            if (!isSource)
            {
                continue;
            }

            DateTime writtenAt = File.GetLastWriteTime(file);
            if (newest is null || writtenAt > newest)
            {
                newest = writtenAt;
            }
        }

        return newest;
    }

    private static DateTime? Newest(DateTime? left, DateTime? right)
        => left is null ? right : right is null ? left : left > right ? left : right;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
        }
    }
}
