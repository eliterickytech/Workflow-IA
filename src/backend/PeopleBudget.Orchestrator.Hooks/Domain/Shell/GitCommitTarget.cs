using PeopleBudget.Orchestrator.Hooks.Domain.Guards;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Shell;

public sealed record GitCommitTarget(string Directory, List<string> Tokens);

/// <summary>Resolve somente navegacao estatica e -C; nao executa nem interpreta codigo do shell.</summary>
public static class GitCommitTargets
{
  public static List<GitCommitTarget> Resolve(IReadOnlyList<string> segments, string initialDirectory)
  {
    var current = FullPath(initialDirectory, Environment.CurrentDirectory);
    var stack = new Stack<string>();
    var result = new List<GitCommitTarget>();
    var lastCommit = segments.ToList().FindLastIndex(s => CommitNoVerifyRule.IsGitCommit(ShellCommandParser.Tokenize(s)));
    foreach (var segment in segments.Take(lastCommit + 1))
    {
      var tokens = ShellCommandParser.Tokenize(segment);
      if (tokens.Count == 0) continue;
      if (tokens[0].Equals("popd", StringComparison.OrdinalIgnoreCase)
        || tokens[0].Equals("Pop-Location", StringComparison.OrdinalIgnoreCase))
      {
        if (stack.TryPop(out var previous)) current = previous;
        continue;
      }
      if (new[] { "cd", "chdir", "Set-Location", "Push-Location", "pushd" }.Contains(tokens[0], StringComparer.OrdinalIgnoreCase))
      {
        var path = tokens.Skip(1).Where(t => t is not ("/d" or "-Path" or "-LiteralPath" or "--")).ToList();
        if (path.Count != 1 || path[0].IndexOfAny(['$', '`']) >= 0) throw new ArgumentException("Diretorio dinamico: use git -C com caminho explicito para o commit.");
        if (tokens[0].Equals("pushd", StringComparison.OrdinalIgnoreCase) || tokens[0].Equals("Push-Location", StringComparison.OrdinalIgnoreCase)) stack.Push(current);
        current = FullPath(path[0], current);
        continue;
      }
      if (!CommitNoVerifyRule.IsGitCommit(tokens)) continue;
      var directory = current;
      for (var i = 1; i < tokens.Count && tokens[i] != "commit"; i++)
      {
        if (tokens[i] == "-C" && i + 1 < tokens.Count) directory = FullPath(tokens[++i], directory);
        else throw new ArgumentException("Use git -C com caminho explicito, sem sobrescrever a configuracao Git no commit.");
      }
      result.Add(new(directory, tokens));
    }
    return result;
  }

  private static string FullPath(string path, string current)
  {
    if (OperatingSystem.IsWindows() && path.Length >= 3 && path[0] == '/' && char.IsAsciiLetter(path[1]) && path[2] == '/')
      path = path[1] + ":" + path[2..];
    return Path.GetFullPath(path, current);
  }
}
