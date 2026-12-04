using System.Diagnostics;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// A build artifact that must be refreshed before the local services go up.
/// </summary>
/// <param name="Key">Short selector accepted on the command line.</param>
/// <param name="DisplayName">Human readable name shown in the console.</param>
/// <param name="Command">Executable invoked to produce the artifact.</param>
/// <param name="Arguments">Arguments passed to the executable.</param>
/// <param name="ExpectedOutput">Absolute path of the file the publish must produce.</param>
/// <param name="FailureHint">Extra guidance printed when the publish fails.</param>
/// <param name="WorkingDirectory">Diretorio de onde o comando roda. Null usa a raiz do
/// repositorio — o padrao para os publish do dotnet. O build do frontend precisa rodar de
/// dentro de src/frontend, onde estao o package.json e o node_modules.</param>
internal sealed record ArtifactDefinition(
    string Key,
    string DisplayName,
    string Command,
    IReadOnlyList<string> Arguments,
    string ExpectedOutput,
    string? FailureHint,
    string? WorkingDirectory = null);

/// <summary>
/// Outcome of publishing one artifact.
/// </summary>
/// <param name="Artifact">The artifact that was requested.</param>
/// <param name="Published">True when the publish finished and produced the file.</param>
/// <param name="WrittenAt">Timestamp of the produced file, when it exists.</param>
/// <param name="Error">Failure description when the publish did not succeed.</param>
internal sealed record ArtifactPublishResult(
    ArtifactDefinition Artifact,
    bool Published,
    DateTime? WrittenAt,
    string? Error);

/// <summary>
/// Publishes the executables the orchestrator depends on but that are not part of
/// the API/frontend processes: today only ma-hooks (guardrail enforcement invoked by
/// the AI harnesses). It lives outside source control, so a stale binary silently
/// keeps running old behaviour - publishing it at startup keeps the local environment
/// honest.
///
/// It is PUBLISHED, never merely built: a build output is an executable plus a hundred
/// loose dependencies, so a partial build leaves a fresh .exe next to a stale dll and
/// the timestamp check below says everything is fine. Publishing also makes the
/// developer machine produce the same shape the Desktop ships (self-contained
/// sidecars), instead of two different artifacts for the same binary.
///
/// pb-mcp saiu na RIC-253. As tools proprias sao atendidas dentro da propria API pelo
/// gateway /mcp, entao nao ha mais um binario a publicar a cada subida — e some com ele
/// a classe de falha que motivou este publisher: o executavel desatualizado que tirava
/// as tools do ar sem aviso.
/// </summary>
internal static class ArtifactPublisher
{
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Builds the artifact catalog for a given repository root.
    /// </summary>
    /// <param name="repositoryRoot">Absolute path of the repository root.</param>
    /// <param name="fullBundle">
    /// Modo <c>--desktop</c>: publica TUDO que o pacote leva — backend, frontend e worker, alem
    /// do ma-hooks de sempre.
    ///
    /// <para>Fora desse modo, backend e worker sobem por <c>dotnet run</c> a partir dos fontes,
    /// que em desenvolvimento e o que vale; publicar seria trabalho jogado fora a cada subida.
    /// Para empacotar, porem, "compila ao subir" nao serve: o que vai para a maquina do usuario
    /// e binario, e binario precisa existir.</para>
    /// </param>
    public static IReadOnlyList<ArtifactDefinition> BuildCatalog(string repositoryRoot, bool fullBundle = false)
    {
        string hooksProject = Path.Combine(repositoryRoot, "src", "backend", "PeopleBudget.Orchestrator.Hooks");
        string apiProject = Path.Combine(repositoryRoot, "src", "backend", "PeopleBudget.Orchestrator.API");
        string workerProject = Path.Combine(repositoryRoot, "src", "backend", "PeopleBudget.Orchestrator.Worker");
        string frontend = Path.Combine(repositoryRoot, "src", "frontend");

        List<ArtifactDefinition> bundle = fullBundle
            ?
            [
                new ArtifactDefinition(
                    "backend",
                    "Backend (PeopleBudget.Orchestrator.API)",
                    "dotnet",
                    ["publish", apiProject, "-c", "Release", "-r", "win-x64", "--self-contained", "true",
                     "-o", Path.Combine(apiProject, "bin", "publish"), "--nologo", "-v", "q"],
                    Path.Combine(apiProject, "bin", "publish", "PeopleBudget.Orchestrator.API.exe"),
                    null),
                new ArtifactDefinition(
                    "worker",
                    "Worker de execucao",
                    "dotnet",
                    ["publish", workerProject, "-c", "Release", "-r", "win-x64", "--self-contained", "true",
                     "-o", Path.Combine(workerProject, "bin", "publish"), "--nologo", "-v", "q"],
                    Path.Combine(workerProject, "bin", "publish", "PeopleBudget.Orchestrator.Worker.exe"),
                    null),
                new ArtifactDefinition(
                    "frontend",
                    "Portal Admin (build de producao)",
                    "cmd.exe",
                    ["/c", "npm", "run", "build"],
                    Path.Combine(frontend, "dist", "index.html"),
                    "o build do vite exige node_modules; rode 'npm install' em src/frontend.",
                    frontend),
            ]
            : [];

        bundle.AddRange(
        [
            new ArtifactDefinition(
                "hooks",
                "Guardrails (ma-hooks)",
                "dotnet",
                ["run", "--project", hooksProject, "--", "publish"],
                Path.Combine(repositoryRoot, ".ai", "hooks", "bin", "ma-hooks.dll"),
                "rode 'dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- publish' na raiz do repositorio para ver o erro do publish."),
        ]);

        return bundle;
    }

    /// <summary>
    /// Publishes one artifact and reports the outcome. Never throws: a failure here
    /// must not stop the services from starting.
    /// </summary>
    /// <param name="artifact">Artifact to publish.</param>
    /// <param name="workingDirectory">Directory the publish command runs from.</param>
    public static ArtifactPublishResult Publish(ArtifactDefinition artifact, string workingDirectory)
    {
        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = artifact.Command,
                WorkingDirectory = artifact.WorkingDirectory ?? workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            foreach (string argument in artifact.Arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return new ArtifactPublishResult(artifact, false, null, "nao foi possivel criar o processo");
            }

            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit((int)PublishTimeout.TotalMilliseconds))
            {
                TryKill(process);
                return new ArtifactPublishResult(artifact, false, null, "tempo limite excedido");
            }

            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                string diagnostics = FirstLine(errorTask.GetAwaiter().GetResult())
                    ?? LastLine(outputTask.GetAwaiter().GetResult())
                    ?? $"exit code {process.ExitCode}";
                return new ArtifactPublishResult(artifact, false, null, diagnostics);
            }

            if (!File.Exists(artifact.ExpectedOutput))
            {
                return new ArtifactPublishResult(artifact, false, null, $"arquivo nao gerado: {artifact.ExpectedOutput}");
            }

            return new ArtifactPublishResult(artifact, true, File.GetLastWriteTime(artifact.ExpectedOutput), null);
        }
        catch (Exception exception)
        {
            return new ArtifactPublishResult(artifact, false, null, exception.Message);
        }
    }

    /// <summary>
    /// Timestamp of an artifact already on disk, or null when it was never published.
    /// </summary>
    /// <param name="artifact">Artifact to inspect.</param>
    public static DateTime? ExistingTimestamp(ArtifactDefinition artifact)
    {
        try
        {
            return File.Exists(artifact.ExpectedOutput) ? File.GetLastWriteTime(artifact.ExpectedOutput) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
        }
    }

    private static string? FirstLine(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                return trimmed;
            }
        }

        return null;
    }

    /// <summary>Falha do publish costuma sair no stdout (o dotnet manda o erro do
    /// build para la); a ultima linha util e a que explica o motivo.</summary>
    private static string? LastLine(string text)
    {
        string? last = null;
        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0)
            {
                last = trimmed;
            }
        }

        return last;
    }
}
