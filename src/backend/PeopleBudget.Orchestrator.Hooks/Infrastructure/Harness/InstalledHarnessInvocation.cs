using System.Diagnostics;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Harness;

internal sealed class InstalledHarnessInvocation(InstalledHarnessProfile profile, string client, string profileFile)
{
  public static InstalledHarnessInvocation? Current { get; private set; }
  public InstalledHarnessProfile Profile { get; } = profile;
  public string Client { get; } = client;

  public static bool Configure(string client)
  {
    if (client is not ("codex" or "claude" or "gemini" or "copilot" or "kiro"))
      return false;

    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    var installed = directory.Parent is { Name: "runtime", Parent: { Name: "harness" } installedRoot }
      && File.Exists(Path.Combine(directory.FullName, ".installed"));
    var path = installed ? Path.Combine(directory.Parent!.Parent!.FullName, "profile.json")
      : InstalledHarnessProfile.FileFor(UserSessionFile.DefaultHome());
    var profile = InstalledHarnessProfile.ReadFile(path);
    if (profile is null || !File.Exists(Path.Combine(profile.Repository, "AGENTS.md")))
      return false;

    Current = new(profile, client, path);
    return true;
  }

  public string RewriteBootstrap(string text, bool includeInstructions)
  {
    if (includeInstructions)
    {
      var guidance = File.ReadAllText(Path.Combine(Profile.Repository, "AGENTS.md"));
      var skills = Path.Combine(Profile.Repository, ".ai", Profile.ProjectSlug, "skills");
      text += $"\n\nInstrucoes do centralizador {Profile.Repository}:\n{guidance}"
        + $"\nHabilidades do projeto ativo: {skills}. Leia o SKILL.md aplicavel.";
    }

    var command = $"dotnet \"{Path.Combine(AppContext.BaseDirectory, "ma-hooks.dll").Replace('\\', '/')}\" global {Client}";
    const string startup = "src/scripts-utils/start-workflow-ai/bin/publish/start-workflow-ai.exe";
    return text.Replace("dotnet .ai/hooks/bin/ma-hooks.dll", command, StringComparison.Ordinal)
      .Replace(startup, command + " start-services", StringComparison.Ordinal);
  }

  public bool HasLocalKiroHook(string eventName, string? cwd)
  {
    var names = new Dictionary<string, string>(StringComparer.Ordinal)
    {
      ["UserPromptSubmit"] = "harness-user-prompt-submit.json",
      ["PreToolUse"] = "harness-pre-tool-use.json",
      ["PostToolUse"] = "harness-post-tool-use.json",
      ["Stop"] = "harness-stop.json"
    };
    if (cwd is null || !names.TryGetValue(eventName, out var name)) return false;
    var relative = Path.GetRelativePath(Profile.Repository, cwd);
    return !Path.IsPathRooted(relative) && relative != ".."
      && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
      && File.Exists(Path.Combine(Profile.Repository, ".kiro", "hooks", name));
  }

  public bool ClaimKiroStartup(string? sessionId)
  {
    if (string.IsNullOrWhiteSpace(sessionId)) return true;
    var directory = Path.Combine(Path.GetDirectoryName(profileFile)!, "sessions");
    Directory.CreateDirectory(directory);
    var flag = Path.Combine(directory, "kiro-" + HarnessSessionKey.Of(sessionId));
    try
    {
      using var stream = File.Open(flag, FileMode.CreateNew);
      return true;
    }
    catch (IOException) when (File.Exists(flag)) { return false; }
  }

  public async Task<int> StartServicesAsync()
  {
    if (!OperatingSystem.IsWindows())
    {
      Console.Error.WriteLine($"Siga a secao de inicializacao do AGENTS.md em {Profile.Repository}.");
      return 1;
    }

    const string project = "src/scripts-utils/start-workflow-ai";
    const string output = project + "/bin/publish";
    var executable = Path.Combine(Profile.Repository, output, "start-workflow-ai.exe");
    if (!File.Exists(executable))
    {
      var result = await RunAsync("dotnet", ["publish", project, "-c", "Release", "-o", output]);
      if (result != 0) return result;
    }

    return await RunAsync(executable, []);
  }

  private async Task<int> RunAsync(string executable, string[] arguments)
  {
    var startInfo = new ProcessStartInfo(executable) { WorkingDirectory = Profile.Repository };
    foreach (var argument in arguments)
      startInfo.ArgumentList.Add(argument);
    using var process = Process.Start(startInfo);
    if (process is null) return 1;
    await process.WaitForExitAsync();
    return process.ExitCode;
  }
}
