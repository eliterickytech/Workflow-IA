using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;
using PeopleBudget.Orchestrator.Hooks.Domain.Guards;
using PeopleBudget.Orchestrator.Hooks.Domain.Shell;
using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

public sealed class MongoReviewGuardHook(IExecutionState state, IWorkspace workspace,
  IProcessRunner processes, IMongoReviewGateClient client) : IHook
{
  public string Name => "mongo_review_guard";
  public HookDecision Execute(HookPayload payload)
  {
    var commands = ShellCommandParser.SplitSegments(payload.Command ?? string.Empty).ToList();
    var segments = commands
      .Select(ShellCommandParser.Tokenize).Where(CommitNoVerifyRule.IsGitCommit).ToList();
    if (segments.Count == 0 || !state.HasActiveExecution) return HookDecision.Allow();
    List<GitCommitTarget> targets;
    try { targets = GitCommitTargets.Resolve(commands, string.IsNullOrWhiteSpace(payload.Cwd) ? workspace.ProjectRoot : payload.Cwd); }
    catch (ArgumentException ex) { return HookDecision.Block(ex.Message); }
    foreach (var target in targets)
    {
      var tokens = target.Tokens;
      var root = target.Directory;
      var scope = InspectScope(root, commands.Count != 1 || !UsesPreparedIndex(tokens));
      if (scope.Error is not null) return HookDecision.Block(scope.Error);
      if (!scope.Required) continue;
      if (string.IsNullOrWhiteSpace(state.ExecutionId)) return HookDecision.Block("Revisao MongoDB exige execucao registrada para a alteracao de acesso a dados.");
      if (commands.Count != 1)
        return HookDecision.Block("Acesso a dados alterado. Execute o commit em um comando separado para validar o index Git atual.");
      if (!UsesPreparedIndex(tokens))
        return HookDecision.Block("Prepare o index antes da revisao MongoDB; commit com inclusao automatica de arquivos nao e permitido.");
      var head = processes.Run("git", "rev-parse HEAD", root, 10);
      var branch = processes.Run("git", "symbolic-ref --short HEAD", root, 10);
      var index = processes.Run("git", "ls-files --stage -z", root, 10);
      var remote = processes.Run("git", "remote get-url origin", root, 10);
      if (!head.Ok || !branch.Ok || !index.Ok || !remote.Ok)
        return HookDecision.Block("Nao foi possivel identificar o repositorio/index para revisao MongoDB.");
      var repo = remote.StdOut.Trim().TrimEnd('/').Split('/').Last();
      if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) repo = repo[..^4];
      var verdict = client.Check(state.ExecutionId, repo,
        MongoReviewFingerprint.Compute(head.StdOut, branch.StdOut, index.StdOut, remote.StdOut));
      if (!verdict.Allowed) return HookDecision.Block($"[mongo_review_guard] {verdict.Reason}");
    }
    return HookDecision.Allow();
  }

  private (bool Required, string? Error) InspectScope(string root, bool mayChangeIndex)
  {
    var staged = processes.Run("git", "diff --cached --name-only -z --no-renames", root, 10);
    if (!staged.Ok) return (false, "Nao foi possivel inspecionar os arquivos preparados no repositorio alvo do commit.");
    var files = staged.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
    if (mayChangeIndex)
    {
      var working = processes.Run("git", "diff HEAD --name-only -z --no-renames", root, 10);
      var untracked = processes.Run("git", "ls-files --others --exclude-standard -z", root, 10);
      if (!working.Ok || !untracked.Ok) return (false, "Nao foi possivel inspecionar os arquivos que o comando pode incluir no commit.");
      files.UnionWith(working.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries));
      files.UnionWith(untracked.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries));
    }
    foreach (var file in files.Where(MongoChangeScope.IsCandidate))
    {
      if (file.IndexOfAny(['"', '\r', '\n']) >= 0) return (false, "Nome de arquivo nao suportado para inspecao do diff.");
      var before = processes.Run("git", $"show \"HEAD:{file}\"", root, 10);
      var after = processes.Run("git", $"show \":{file}\"", root, 10);
      var workingContent = mayChangeIndex ? workspace.ReadFile(Path.Combine(root, file)) : null;
      if (MongoChangeScope.RequiresReview(file, before.Ok ? before.StdOut : null,
        after.Ok ? after.StdOut : null) || mayChangeIndex && MongoChangeScope.RequiresReview(file, null, workingContent))
        return (true, null);
      if (!before.Ok && !after.Ok && workingContent is null) return (false, "Nao foi possivel ler o conteudo do arquivo alterado para conferir o acesso a dados.");
    }
    return (false, null);
  }

  private static bool UsesPreparedIndex(List<string> tokens)
  {
    var i = 1;
    while (i < tokens.Count && tokens[i] != "commit")
    {
      if (tokens[i] != "-C" || i + 1 >= tokens.Count) return false;
      i += 2;
    }
    for (i++; i < tokens.Count; i++)
    {
      var option = tokens[i];
      if (option is "-m" or "--message" or "-F" or "--file")
      {
        if (++i >= tokens.Count) return false;
      }
      else if (option.StartsWith("--message=", StringComparison.Ordinal)
        || option.StartsWith("--file=", StringComparison.Ordinal)) continue;
      else if (option is not ("-n" or "--no-verify" or "-q" or "--quiet" or "--amend"
        or "--no-edit" or "--allow-empty" or "-s" or "--signoff")) return false;
    }
    return true;
  }
}
