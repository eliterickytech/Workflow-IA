using System.Diagnostics;

namespace PeopleBudget.Orchestrator.Shared.Cli;

/// <summary>
/// Shared git helper for the knowledge indexers and the freshness poller.
/// </summary>
public static class GitCommandHelper
{
  /// <summary>
  /// Reads the HEAD commit SHA of a repository via "git rev-parse HEAD".
  /// </summary>
  /// <param name="repositoryPath">Local repository path.</param>
  /// <param name="ct">Cancellation token.</param>
  /// <returns>The commit SHA, or null when git fails or the path is not a repository.</returns>
  public static async Task<string?> TryGetHeadCommitShaAsync(
    string repositoryPath,
    CancellationToken ct = default)
  {
    try
    {
      using var process = new Process
      {
        StartInfo = new ProcessStartInfo
        {
          FileName = "git",
          Arguments = $"-C \"{repositoryPath}\" rev-parse HEAD",
          RedirectStandardOutput = true,
          RedirectStandardError = true,
          UseShellExecute = false,
          CreateNoWindow = true
        }
      };

      process.Start();
      var stdout = await process.StandardOutput.ReadToEndAsync(ct);
      await process.WaitForExitAsync(ct);
      return process.ExitCode == 0 ? stdout.Trim() : null;
    }
    catch (OperationCanceledException)
    {
      throw;
    }
    catch
    {
      return null;
    }
  }
}
