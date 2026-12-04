using System.Diagnostics;
using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Git;

/// <summary>
/// IGitClient via processo `git` (capture de stdout, timeouts curtos).
/// Toda falha degrada para vazio/null — hook nunca quebra.
/// </summary>
public sealed class ProcessGitClient : IGitClient
{
  public string? FindRepoRoot(string path)
  {
    try
    {
      var dir = new DirectoryInfo(File.Exists(path) ? Path.GetDirectoryName(path)! : path);
      while (dir is not null)
      {
        if (Directory.Exists(Path.Combine(dir.FullName, ".git"))
            || File.Exists(Path.Combine(dir.FullName, ".git")))
          return dir.FullName;
        dir = dir.Parent;
      }
      return null;
    }
    catch (Exception)
    {
      return null;
    }
  }

  public bool RefExists(string repoPath, string gitRef)
    => Run(repoPath, ["rev-parse", "--verify", "--quiet", gitRef], 5000).ExitCode == 0;

  public IReadOnlyList<string> DiffNameOnly(string repoPath, string gitRef)
  {
    var (exitCode, stdout) = Run(repoPath, ["diff", "--name-only", gitRef], 10000);
    if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout)) return [];
    return stdout
      .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(l => l.Replace('\\', '/'))
      .ToList();
  }

  public string? DiffStat(string repoPath)
  {
    var (exitCode, stdout) = Run(repoPath, ["diff", "--stat", "HEAD"], 10000);
    if (exitCode != 0) return null;
    var trimmed = stdout.Trim();
    return trimmed.Length == 0 ? null : trimmed;
  }

  /// <summary>Bases candidatas, da branch de desenvolvimento para a de producao.</summary>
  private static readonly string[] BaseCandidates = ["origin/develop", "origin/dev", "origin/master", "origin/main"];

  public BranchChanges ChangesAgainstBase(string repoPath)
  {
    try
    {
      string? chosenRef = null;
      string? chosenMergeBase = null;
      var fewestCommits = int.MaxValue;
      var candidates = new List<BaseCandidate>();
      foreach (var candidate in BaseCandidates)
      {
        var (mbExit, mbOut) = Run(repoPath, ["merge-base", "HEAD", candidate], 5000);
        var mergeBase = mbOut.Trim();
        if (mbExit != 0 || mergeBase.Length == 0) continue;

        var (countExit, countOut) = Run(repoPath, ["rev-list", "--count", $"{mergeBase}..HEAD"], 5000);
        if (countExit != 0 || !int.TryParse(countOut.Trim(), out var count)) continue;
        candidates.Add(new BaseCandidate(candidate, count));
        if (count >= fewestCommits) continue;

        fewestCommits = count;
        chosenRef = candidate;
        chosenMergeBase = mergeBase;
      }

      var files = new List<string>();
      files.AddRange(Lines(Run(repoPath, ["diff", "--name-only", chosenMergeBase ?? "HEAD"], 10000)));
      files.AddRange(Lines(Run(repoPath, ["diff", "--name-only", "--cached"], 10000)));
      files.AddRange(Lines(Run(repoPath, ["ls-files", "--others", "--exclude-standard"], 10000)));

      var (branchExit, branchOut) = Run(repoPath, ["rev-parse", "--abbrev-ref", "HEAD"], 5000);
      var branch = branchExit == 0 && branchOut.Trim() is { Length: > 0 } b && b != "HEAD" ? b : null;
      var remoteExists = branch is not null
        && Run(repoPath, ["rev-parse", "--verify", "--quiet", $"refs/remotes/origin/{branch}"], 5000).ExitCode == 0;
      var ahead = 0;
      if (remoteExists)
      {
        var (aheadExit, aheadOut) = Run(repoPath, ["rev-list", "--count", $"origin/{branch}..HEAD"], 5000);
        if (aheadExit == 0) int.TryParse(aheadOut.Trim(), out ahead);
      }
      var (statusExit, statusOut) = Run(repoPath, ["status", "--porcelain", "--untracked-files=no"], 10000);

      return new BranchChanges(chosenRef, files.Distinct(StringComparer.Ordinal).ToList())
      {
        Branch = branch,
        Candidates = candidates,
        CreatedFrom = branch is null ? null : CreatedFrom(repoPath, branch),
        RemoteBranchExists = remoteExists,
        AheadOfRemote = ahead,
        HasUncommitted = statusExit == 0 && statusOut.Trim().Length > 0,
      };
    }
    catch (Exception)
    {
      return BranchChanges.None;
    }
  }

  /// <summary>Ref de criacao da branch no reflog dela (entrada mais antiga), ex.: origin/master.
  /// Null quando a branch nasceu de HEAD/sha ou o reflog expirou.</summary>
  private static string? CreatedFrom(string repoPath, string branch)
  {
    var entries = Lines(Run(repoPath, ["reflog", "show", "--format=%gs", $"refs/heads/{branch}"], 5000)).ToList();
    if (entries.Count == 0) return null;
    const string marker = "branch: Created from ";
    var oldest = entries[^1];
    if (!oldest.StartsWith(marker, StringComparison.Ordinal)) return null;
    var from = oldest[marker.Length..].Trim();
    return from.Length == 0 || from == "HEAD" || from.All(Uri.IsHexDigit) ? null : from;
  }

  private static IEnumerable<string> Lines((int ExitCode, string Stdout) result)
  {
    if (result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.Stdout)) return [];
    return result.Stdout
      .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(l => l.Replace('\\', '/'));
  }

  private static (int ExitCode, string Stdout) Run(string cwd, string[] args, int timeoutMs)
  {
    try
    {
      var psi = new ProcessStartInfo
      {
        FileName = "git",
        WorkingDirectory = cwd,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
      };
      foreach (var a in args) psi.ArgumentList.Add(a);

      using var proc = Process.Start(psi);
      if (proc is null) return (-1, string.Empty);

      var stdout = proc.StandardOutput.ReadToEnd();
      if (!proc.WaitForExit(timeoutMs))
      {
        try { proc.Kill(entireProcessTree: true); } catch (Exception) { }
        return (-1, string.Empty);
      }
      return (proc.ExitCode, stdout);
    }
    catch (Exception)
    {
      return (-1, string.Empty);
    }
  }
}
