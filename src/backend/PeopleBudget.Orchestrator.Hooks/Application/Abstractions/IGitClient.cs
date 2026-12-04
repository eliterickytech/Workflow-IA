namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Porta de operacoes git locais usadas pelos hooks (diff pos-merge, diff
/// pos-subagente). Toda falha degrada para vazio/null — hook nunca quebra.
/// </summary>
public interface IGitClient
{
  /// <summary>Sobe diretorios ate achar `.git`. Null se nao houver repo.</summary>
  string? FindRepoRoot(string path);

  /// <summary>True se `ref` (ex.: origin/dev) existe no repo.</summary>
  bool RefExists(string repoPath, string gitRef);

  /// <summary>`git diff --name-only {ref}` — paths normalizados com `/`.</summary>
  IReadOnlyList<string> DiffNameOnly(string repoPath, string gitRef);

  /// <summary>`git diff --stat HEAD` — null/vazio se sem mudancas ou falha.</summary>
  string? DiffStat(string repoPath);

  /// <summary>
  /// Tudo o que a branch atual mudou em relacao a sua base: commits desde o merge-base com a
  /// base mais proxima (origin/develop, origin/dev, origin/master, origin/main), mais o que esta
  /// staged, unstaged e untracked. Paths relativos ao repo, com <c>/</c>. Falha ou repo sem
  /// remoto conhecido degradam para o diff contra HEAD mais untracked.
  /// </summary>
  BranchChanges ChangesAgainstBase(string repoPath);
}

/// <summary>Base candidata da branch: a ref remota e quantos commits a branch tem desde o
/// merge-base com ela. A menor distancia e a base mais proxima.</summary>
/// <param name="Ref">Ref remota (ex.: origin/master).</param>
/// <param name="Ahead">Commits da branch desde o merge-base com a ref.</param>
public sealed record BaseCandidate(string Ref, int Ahead);

/// <summary>Alteracoes da branch: a base usada (ref e merge-base) e os arquivos tocados, mais o
/// estado de entrega (branch, origem registrada pelo git, push e working tree).</summary>
/// <param name="BaseRef">Ref escolhida como base (ex.: origin/dev); null quando so HEAD.</param>
/// <param name="Files">Arquivos alterados, relativos ao repo, sem repeticao.</param>
public sealed record BranchChanges(string? BaseRef, IReadOnlyList<string> Files)
{
  /// <summary>Nenhuma alteracao encontrada.</summary>
  public static BranchChanges None { get; } = new(null, []);

  /// <summary>Branch em checkout (ex.: DRHOPERACAO-941); null em HEAD destacado ou falha.</summary>
  public string? Branch { get; init; }

  /// <summary>Todas as bases candidatas que existem no repo, com a distancia de cada uma.</summary>
  public IReadOnlyList<BaseCandidate> Candidates { get; init; } = [];

  /// <summary>Ref de onde o git diz que a branch foi criada (reflog "branch: Created from
  /// origin/master", gravado pelo <c>git checkout -b X origin/master</c> do git-branch-setup);
  /// null quando o reflog nao tem a criacao.</summary>
  public string? CreatedFrom { get; init; }

  /// <summary>A branch existe no remoto (origin/{branch}).</summary>
  public bool RemoteBranchExists { get; init; }

  /// <summary>Commits locais ainda nao enviados ao origin/{branch}.</summary>
  public int AheadOfRemote { get; init; }

  /// <summary>Ha alteracao rastreada nao commitada (staged ou unstaged).</summary>
  public bool HasUncommitted { get; init; }
}
