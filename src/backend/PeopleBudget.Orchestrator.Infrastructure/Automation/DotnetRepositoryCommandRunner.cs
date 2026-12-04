using System.Diagnostics;
using System.Text;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.Infrastructure.Automation;

internal static class DotnetRepositoryCommandRunner
{
  public static async Task<RepositoryCommandResult> RunAsync(
    string actionType,
    ExecutionWorkspaceInfo workspace,
    string commandArguments,
    string targetPath,
    string logFileName,
    TimeSpan timeout,
    CancellationToken ct,
    string commandName = "dotnet")
  {
    var startedAt = DateTime.UtcNow;
    Directory.CreateDirectory(workspace.LogsPath);

    var logPath = Path.Combine(workspace.LogsPath, logFileName);
    var process = new Process
    {
      StartInfo = new ProcessStartInfo(commandName == "npm" && OperatingSystem.IsWindows() ? "cmd.exe" : commandName,
        commandName == "npm" && OperatingSystem.IsWindows() ? "/d /s /c npm " + commandArguments : commandArguments)
      {
        WorkingDirectory = workspace.RepositoryPath,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
      }
    };
    process.StartInfo.Environment["CI"] = "true";

    try
    {
      process.Start();

      var standardOutputTask = process.StandardOutput.ReadToEndAsync();
      var standardErrorTask = process.StandardError.ReadToEndAsync();

      using var timeoutCts = new CancellationTokenSource(timeout);
      using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

      try
      {
        await process.WaitForExitAsync(linkedCts.Token);
      }
      catch (OperationCanceledException) when (!ct.IsCancellationRequested && timeoutCts.IsCancellationRequested)
      {
        TryKill(process);
        await process.WaitForExitAsync(CancellationToken.None);

        var timedOutOutput = await BuildCombinedOutputAsync(standardOutputTask, standardErrorTask);
        var completedAt = DateTime.UtcNow;

        await WriteLogAsync(logPath, actionType, targetPath, commandArguments, timedOutOutput, completedAt, commandName);

        return new RepositoryCommandResult(
          actionType,
          targetPath,
          "Failed",
          BuildSummary(commandArguments, targetPath, logPath, timedOutOutput, completedAt, "Timed out", commandName),
          $"Command timed out after {timeout.TotalMinutes:0} minute(s).",
          startedAt,
          completedAt);
      }
      catch (OperationCanceledException)
      {
        TryKill(process);
        await process.WaitForExitAsync(CancellationToken.None);
        throw;
      }

      var combinedOutput = await BuildCombinedOutputAsync(standardOutputTask, standardErrorTask);
      var finishedAt = DateTime.UtcNow;

      await WriteLogAsync(logPath, actionType, targetPath, commandArguments, combinedOutput, finishedAt, commandName);

      return process.ExitCode == 0
        ? new RepositoryCommandResult(
          actionType,
          targetPath,
          "Success",
          BuildSummary(commandArguments, targetPath, logPath, combinedOutput, finishedAt, $"Exit code {process.ExitCode}", commandName),
          null,
          startedAt,
          finishedAt)
        : new RepositoryCommandResult(
          actionType,
          targetPath,
          "Failed",
          BuildSummary(commandArguments, targetPath, logPath, combinedOutput, finishedAt, $"Exit code {process.ExitCode}", commandName),
          $"Command exited with code {process.ExitCode}.",
          startedAt,
          finishedAt);
    }
    finally
    {
      process.Dispose();
    }
  }

  public static string? FindSolution(string repositoryPath)
    => EnumerateFiles(repositoryPath, "*.sln")
      .OrderBy(path => path.Length)
      .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
      .FirstOrDefault();

  public static string? FindBuildTarget(string repositoryPath)
    => FindSolution(repositoryPath) ??
       EnumerateFiles(repositoryPath, "*.csproj")
         .OrderBy(IsTestProject)
         .ThenBy(path => path.Length)
         .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
         .FirstOrDefault();

  public static string? FindTestTarget(string repositoryPath)
  {
    var testProjects = EnumerateFiles(repositoryPath, "*.csproj")
      .Where(IsTestProject)
      .OrderBy(path => path.Length)
      .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
      .ToList();

    if (testProjects.Count == 0)
      return null;

    return FindSolution(repositoryPath) ?? testProjects[0];
  }

  private static IEnumerable<string> EnumerateFiles(string repositoryPath, string searchPattern)
  {
    if (string.IsNullOrWhiteSpace(repositoryPath) || !Directory.Exists(repositoryPath))
      return Enumerable.Empty<string>();

    return Directory.EnumerateFiles(repositoryPath, searchPattern, SearchOption.AllDirectories);
  }

  private static bool IsTestProject(string projectPath)
  {
    var fileName = Path.GetFileNameWithoutExtension(projectPath);
    return fileName.Contains("Test", StringComparison.OrdinalIgnoreCase);
  }

  private static async Task<string> BuildCombinedOutputAsync(
    Task<string> standardOutputTask,
    Task<string> standardErrorTask)
  {
    var standardOutput = await standardOutputTask;
    var standardError = await standardErrorTask;

    var builder = new StringBuilder();

    if (!string.IsNullOrWhiteSpace(standardOutput))
    {
      builder.AppendLine("[stdout]");
      builder.AppendLine(standardOutput.Trim());
    }

    if (!string.IsNullOrWhiteSpace(standardError))
    {
      if (builder.Length > 0)
        builder.AppendLine();

      builder.AppendLine("[stderr]");
      builder.AppendLine(standardError.Trim());
    }

    return builder.ToString().Trim();
  }

  private static async Task WriteLogAsync(
    string logPath,
    string actionType,
    string targetPath,
    string commandArguments,
    string output,
    DateTime completedAt,
    string commandName)
  {
    var builder = new StringBuilder();
    builder.AppendLine($"Action: {actionType}");
    builder.AppendLine($"Target: {targetPath}");
    builder.AppendLine($"Command: {commandName} {commandArguments}");
    builder.AppendLine($"CompletedAtUtc: {completedAt:O}");
    builder.AppendLine();
    builder.AppendLine(output);

    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
    await File.WriteAllTextAsync(logPath, builder.ToString(), new UTF8Encoding(false));
  }

  private static string BuildSummary(
    string commandArguments,
    string targetPath,
    string logPath,
    string output,
    DateTime completedAt,
    string status,
    string commandName)
  {
    var preview = output.Length <= 3000
      ? output
      : $"{output[..3000]}\n... [output truncated]";

    return $"""
      Target: {targetPath}
      Command: {commandName} {commandArguments}
      Status: {status}
      CompletedAtUtc: {completedAt:O}
      Log: {logPath}

      {preview}
      """.Trim();
  }

  private static void TryKill(Process process)
  {
    try
    {
      if (!process.HasExited)
        process.Kill(entireProcessTree: true);
    }
    catch
    {
    }
  }
}
