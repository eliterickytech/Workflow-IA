using System.Text;
using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Base de onde a branch da ISSUE saiu num repositorio.</summary>
/// <param name="Repo">Repositorio.</param>
/// <param name="Base">Branch base, sem <c>origin/</c> (ex.: master, develop).</param>
/// <param name="Sha">Commit da base no momento da criacao, quando conhecido.</param>
public sealed record BranchBase(string Repo, string Base, string? Sha);

/// <summary>
/// Registro da base de origem da branch da ISSUE por repositorio, em
/// <c>data/{slug}/out/{ISSUE}/branch-base.md</c>. O destino do PR e esta base.
///
/// <para>Formato, uma linha por repositorio (o <c>base_branch</c> e o <c>base_sha</c> que a skill
/// git-branch-setup devolve):</para>
/// <code>
/// - hr-peoplebudget-management: master 1a2b3c4
/// - hr-peoplebudget-ui: develop
/// </code>
///
/// <para>Quem escreve: a sessao, com a saida do git-branch-setup, ou o proprio gate, que grava a
/// primeira vez que le no reflog da branch a criacao feita pelo <c>git checkout -b {ISSUE}
/// --no-track origin/&lt;base&gt;</c> da skill ("branch: Created from origin/master"). Gravar cedo
/// importa: o reflog e local e expira, o arquivo nao.</para>
/// </summary>
public sealed partial class BranchBaseRegistry
{
  /// <summary>Nome do artefato dentro da pasta da ISSUE.</summary>
  public const string FileName = "branch-base.md";

  [GeneratedRegex(@"^\s*[-*]\s*(?<repo>[A-Za-z0-9][A-Za-z0-9._-]*)\s*:\s*(?:origin/)?(?<base>[A-Za-z0-9][A-Za-z0-9._/-]*)(?:\s+(?<sha>[0-9a-fA-F]{7,40}))?\s*$")]
  private static partial Regex EntryRegex();

  private readonly Dictionary<string, BranchBase> _entries;

  private BranchBaseRegistry(Dictionary<string, BranchBase> entries) => _entries = entries;

  /// <summary>Le o artefato; conteudo nulo devolve registro vazio.</summary>
  /// <param name="text">Conteudo do branch-base.md.</param>
  public static BranchBaseRegistry Parse(string? text)
  {
    var entries = new Dictionary<string, BranchBase>(StringComparer.OrdinalIgnoreCase);
    foreach (var line in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
    {
      var match = EntryRegex().Match(line);
      if (!match.Success) continue;
      var repo = match.Groups["repo"].Value;
      entries[repo] = new BranchBase(repo, match.Groups["base"].Value,
        match.Groups["sha"].Success ? match.Groups["sha"].Value : null);
    }
    return new BranchBaseRegistry(entries);
  }

  /// <summary>Base registrada do repositorio, ou null.</summary>
  /// <param name="repo">Repositorio.</param>
  public BranchBase? Find(string repo) => _entries.TryGetValue(repo, out var entry) ? entry : null;

  /// <summary>Conteudo do arquivo com a linha nova acrescentada.</summary>
  /// <param name="existing">Conteudo atual (null quando o arquivo nao existe).</param>
  /// <param name="issue">ISSUE, para o cabecalho do arquivo novo.</param>
  /// <param name="entry">Base a registrar.</param>
  public static string Append(string? existing, string issue, BranchBase entry)
  {
    var sb = new StringBuilder();
    if (string.IsNullOrWhiteSpace(existing))
      sb.Append("# Base das branches - ").Append(issue).Append("\n\n")
        .Append("Destino obrigatorio do PR de cada repositorio (gravado pelo gate de entrega a partir do git).\n\n");
    else
      sb.Append(existing.TrimEnd()).Append('\n');
    sb.Append("- ").Append(entry.Repo).Append(": ").Append(entry.Base);
    if (!string.IsNullOrWhiteSpace(entry.Sha)) sb.Append(' ').Append(entry.Sha);
    return sb.Append('\n').ToString();
  }

  /// <summary>Nome da branch sem o remoto (origin/master -> master).</summary>
  /// <param name="reference">Ref local ou remota.</param>
  public static string Short(string reference)
    => reference.StartsWith("origin/", StringComparison.OrdinalIgnoreCase) ? reference["origin/".Length..] : reference;
}
