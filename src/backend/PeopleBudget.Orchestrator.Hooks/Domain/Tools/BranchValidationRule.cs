namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Resultado de um comando git ja executado: <c>Ok</c> (exit 0), saida padrao e
/// erro, ambos ja "trimados" como o <c>run_git</c> do <c>validate_branches.py</c>.
/// </summary>
public sealed record GitOutcome(bool Ok, string Output, string Error);

/// <summary>
/// Estado bruto coletado de um repositorio (a regra NAO roda git): existencia do
/// caminho, se e repo git e as saidas dos comandos <c>rev-parse HEAD</c>,
/// resolucao da branch base (campo <c>Dev</c>), <c>merge-base</c> e <c>status --porcelain</c>.
/// Fases nao alcancadas chegam como <c>null</c>.
/// </summary>
public sealed record RepoGitState(
  string RepoKey,
  string? RepoPath,
  bool PathExists,
  bool IsGitRepo,
  GitOutcome? Head,
  GitOutcome? Dev,
  GitOutcome? MergeBase,
  GitOutcome? Status);

/// <summary>
/// Achado da validacao de um repo (porta do dict <c>findings</c> do .py):
/// <c>Status</c> em <c>ok/warn/fail</c> mais a mensagem exibida no relatorio.
/// </summary>
public sealed record RepoFinding(string Repo, string? Path, string Status, string Message);

/// <summary>
/// Regra pura da validacao de branches do <c>git-branch-setup</c> (porta do
/// <c>validate_repo</c> de <c>validate_branches.py</c>): interpreta o
/// <see cref="RepoGitState"/> ja coletado e decide se a branch tem o nome exato
/// esperado, se partiu da base informada (<c>origin/dev</c> por padrao; <c>origin/master</c> para
/// ISSUE de manutencao) e se a working tree esta limpa.
/// Nao executa git — apenas interpreta seus resultados.
/// </summary>
public static class BranchValidationRule
{
  /// <summary>Avalia um repo e devolve o achado (ok/warn/fail) com a mensagem do relatorio.</summary>
  /// <param name="state">Estado git coletado do repo.</param>
  /// <param name="expectedBranch">Nome exato esperado da branch de trabalho.</param>
  /// <param name="baseBranch">Branch de onde a de trabalho deve ter partido.</param>
  public static RepoFinding Evaluate(RepoGitState state, string expectedBranch, string baseBranch = "dev")
  {
    if (!state.PathExists)
      return Fail(state, $"path nao existe: {state.RepoPath}");

    if (!state.IsGitRepo)
      return Fail(state, $"nao eh repo git: {state.RepoPath}");

    var head = state.Head;
    if (head is null || !head.Ok)
      return Fail(state, $"falha ao ler HEAD: {head?.Error ?? string.Empty}");

    var currentBranch = head.Output;
    if (currentBranch != expectedBranch)
      return Fail(state, $"branch atual eh '{currentBranch}', esperado '{expectedBranch}'");

    var dev = state.Dev;
    if (dev is null || !dev.Ok)
      return Fail(state, $"nao foi possivel resolver {baseBranch} (nem origin/{baseBranch} nem {baseBranch} local)");

    var devSha = dev.Output;

    var mergeBaseOutcome = state.MergeBase;
    if (mergeBaseOutcome is null || !mergeBaseOutcome.Ok)
      return Fail(state, $"falha ao calcular merge-base: {mergeBaseOutcome?.Error ?? string.Empty}");

    var mergeBase = mergeBaseOutcome.Output;

    var status = "ok";
    var message = string.Empty;

    if (mergeBase != devSha)
    {
      status = "warn";
      message = $"branch ja divergiu de {baseBranch} (merge-base={Short(mergeBase)} != "
        + $"origin/{baseBranch}={Short(devSha)}). Pode ser intencional se houve commits "
        + "posteriores; verificar manualmente.";
    }

    var statusOutcome = state.Status;
    if (statusOutcome is null || !statusOutcome.Ok)
      return Fail(state, $"falha em git status: {statusOutcome?.Error ?? string.Empty}");

    var hasChanges = statusOutcome.Output.Trim().Length > 0;
    if (hasChanges && status == "ok")
    {
      status = "warn";
      message = "working tree nao esta limpo apos branch setup. "
        + "Verificar se ha commits acidentais.";
    }

    if (status == "ok")
      message = $"branch {expectedBranch} criada corretamente a partir de "
        + $"origin/{baseBranch} ({Short(devSha)}).";

    return new RepoFinding(state.RepoKey, state.RepoPath, status, message);
  }

  private static RepoFinding Fail(RepoGitState state, string message)
    => new(state.RepoKey, state.RepoPath, "fail", message);

  private static string Short(string sha) => sha.Length <= 8 ? sha : sha[..8];
}
