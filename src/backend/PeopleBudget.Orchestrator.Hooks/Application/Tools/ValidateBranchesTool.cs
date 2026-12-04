using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida que as branches criadas pela skill <c>git-branch-setup</c> estao no
/// padrao acordado (porta do <c>validate_branches.py</c>): nome exato
/// <c>{ISSUE}</c>, criada a partir de <c>origin/&lt;base&gt;</c>, working tree limpa e
/// branch em checkout. A base vem de <c>--base</c>: a branch de desenvolvimento do projeto para
/// Story e demais tipos (padrao <c>dev</c>) ou <c>master</c> para ISSUE de manutencao. Usa os
/// caminhos pessoais do Portal, roda git via <see cref="IProcessRunner"/> e delega a
/// interpretacao a <see cref="BranchValidationRule"/>. Exit: 0 tudo passa (pode
/// ter WARN por divergencia/working tree suja), 1 alguma branch reprovada, 2
/// erro de uso (pattern com placeholder, lista de projetos vazia, args ausentes).
/// </summary>
public sealed class ValidateBranchesTool(IProcessRunner process, IWorkspace workspace) : ITool
{
  private const string DefaultPattern = "{ISSUE}";
  private const string DefaultBase = "dev";

  public string Name => "validate_branches";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);

    var issue = args.Get("issue");
    if (string.IsNullOrWhiteSpace(issue))
    {
      Console.WriteLine("[ERRO] --issue obrigatorio.");
      return ToolExit.Usage;
    }

    var projectsArg = args.Get("projects");
    if (string.IsNullOrWhiteSpace(projectsArg))
    {
      Console.WriteLine("[ERRO] --projects obrigatorio.");
      return ToolExit.Usage;
    }

    var pattern = args.GetOr("pattern", DefaultPattern);
    var expectedBranch = pattern.Replace("{ISSUE}", issue);

    if (expectedBranch.Contains('{'))
    {
      Console.WriteLine($"[ERRO] pattern '{pattern}' contem placeholders nao resolvidos.");
      return ToolExit.Usage;
    }

    var baseBranch = args.GetOr("base", DefaultBase).Trim();
    if (!IsBranchName(baseBranch))
    {
      Console.WriteLine($"[ERRO] --base '{baseBranch}' nao e um nome de branch valido.");
      return ToolExit.Usage;
    }

    var projectKeys = projectsArg
      .Split(',')
      .Select(p => p.Trim())
      .Where(p => p.Length > 0)
      .ToList();
    if (projectKeys.Count == 0)
    {
      Console.WriteLine("[ERRO] lista --projects vazia.");
      return ToolExit.Usage;
    }

    var projectsPaths = workspace.ProjectRepositories();
    if (projectsPaths is null)
    {
      Console.WriteLine("[ERRO] Nao foi possivel consultar os caminhos do projeto ativo no Portal.");
      return ToolExit.Fail;
    }

    var results = new List<RepoFinding>();
    foreach (var key in projectKeys)
    {
      if (!projectsPaths.TryGetValue(key, out var repoPath) || string.IsNullOrWhiteSpace(repoPath))
      {
        results.Add(new RepoFinding(key, null, "fail",
          $"cadastre o caminho de '{key}' em Configuracao pessoal > Caminhos de subprojetos."));
        continue;
      }

      results.Add(EvaluateRepo(key, repoPath, expectedBranch, baseBranch));
    }

    return Report(issue, expectedBranch, baseBranch, results);
  }

  /// <summary>Nome de branch sem espaco nem caractere que mude o sentido do argumento do git.</summary>
  private static bool IsBranchName(string value)
    => value.Length > 0
       && !value.StartsWith('-')
       && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '/' or '-');

  private RepoFinding EvaluateRepo(string key, string repoPath, string expectedBranch, string baseBranch)
  {
    var pathExists = Directory.Exists(repoPath);
    var gitMarker = Path.Combine(repoPath, ".git");
    var isGitRepo = pathExists && (Directory.Exists(gitMarker) || File.Exists(gitMarker));

    GitOutcome? head = null;
    GitOutcome? dev = null;
    GitOutcome? mergeBase = null;
    GitOutcome? status = null;

    if (pathExists && isGitRepo)
    {
      head = Git(repoPath, "rev-parse --abbrev-ref HEAD");

      dev = Git(repoPath, $"rev-parse origin/{baseBranch}");
      if (!dev.Ok)
        dev = Git(repoPath, $"rev-parse {baseBranch}");

      var currentBranch = head.Ok ? head.Output : string.Empty;
      var devSha = dev.Ok ? dev.Output : string.Empty;
      mergeBase = Git(repoPath, $"merge-base {currentBranch} {devSha}");

      status = Git(repoPath, "status --porcelain");
    }

    var state = new RepoGitState(key, repoPath, pathExists, isGitRepo, head, dev, mergeBase, status);
    return BranchValidationRule.Evaluate(state, expectedBranch, baseBranch);
  }

  private GitOutcome Git(string repoPath, string arguments)
  {
    var result = process.Run("git", arguments, repoPath);
    return new GitOutcome(result.Ok, result.StdOut.Trim(), result.StdErr.Trim());
  }

  private static int Report(string issue, string expectedBranch, string baseBranch, IReadOnlyList<RepoFinding> results)
  {
    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Validacao de branches para ISSUE {issue}");
    Console.WriteLine($"  Padrao esperado: {expectedBranch}");
    Console.WriteLine($"  Base esperada:   origin/{baseBranch}");
    Console.WriteLine(bar);
    Console.WriteLine();

    var anyFail = false;
    var anyWarn = false;
    foreach (var r in results)
    {
      var label = r.Status switch
      {
        "ok" => "OK  ",
        "warn" => "WARN",
        "fail" => "FAIL",
        _ => "????",
      };
      Console.WriteLine($"  [{label}] {r.Repo,-40}  -> {r.Message}");
      if (r.Status == "fail") anyFail = true;
      else if (r.Status == "warn") anyWarn = true;
    }

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    if (anyFail)
    {
      Console.WriteLine("Resultado: FALHA. Pelo menos uma branch nao passou na validacao. "
        + "Corrigir e re-rodar git-branch-setup.");
      return ToolExit.Fail;
    }
    if (anyWarn)
    {
      Console.WriteLine("Resultado: SUCESSO COM ALERTAS. Verificar warnings acima antes "
        + "de seguir para Step 4.");
      return ToolExit.Ok;
    }
    Console.WriteLine("Resultado: SUCESSO. Todas as branches estao no padrao correto.");
    return ToolExit.Ok;
  }

}
