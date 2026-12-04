using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>
/// Tarefas e repositorios que a sessao declarou fora da entrega, com a justificativa, lidos de
/// <c>data/{slug}/out/{ISSUE}/nao-aplicavel.md</c>.
///
/// <para>Formato, uma linha por item (acento e caixa indiferentes):</para>
/// <code>
/// - T03: nao aplicavel - o calculo ja acontece no worker, ver PR 123
/// - hr-peoplebudget-management: nao aplicavel - so o front muda nesta ISSUE
/// </code>
///
/// <para>A justificativa precisa de <see cref="MinJustificationChars"/> caracteres: "n/a" sozinho
/// e exatamente a leitura apressada que o gate existe para pegar. Linha com justificativa curta e
/// ignorada e a tarefa continua pendente.</para>
/// </summary>
public sealed partial class NotApplicableRegistry
{
  /// <summary>Nome do artefato dentro da pasta da ISSUE.</summary>
  public const string FileName = "nao-aplicavel.md";

  /// <summary>Tamanho minimo da justificativa.</summary>
  public const int MinJustificationChars = 20;

  [GeneratedRegex(@"^\s*[-*]\s*(?:\*\*)?(?<key>[a-z0-9][a-z0-9._-]*)(?:\*\*)?\s*[:–—-]\s*nao\s+(?:se\s+)?aplica(?:vel)?\s*[:–—-]\s*(?<why>.+?)\s*$")]
  private static partial Regex EntryRegex();

  private readonly Dictionary<string, string> _entries;

  private NotApplicableRegistry(Dictionary<string, string> entries) => _entries = entries;

  /// <summary>Registro vazio.</summary>
  public static NotApplicableRegistry Empty { get; } = new(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

  /// <summary>Le o artefato; conteudo nulo devolve registro vazio.</summary>
  /// <param name="text">Conteudo do nao-aplicavel.md.</param>
  public static NotApplicableRegistry Parse(string? text)
  {
    var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (string.IsNullOrWhiteSpace(text)) return new NotApplicableRegistry(entries);

    foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
    {
      var match = EntryRegex().Match(MarkdownSectionParser.Normalize(line));
      if (!match.Success) continue;
      var why = match.Groups["why"].Value.Trim();
      if (why.Length < MinJustificationChars) continue;
      entries[match.Groups["key"].Value] = why;
    }
    return new NotApplicableRegistry(entries);
  }

  /// <summary>A tarefa ou o repositorio foi declarado nao aplicavel com justificativa valida?</summary>
  /// <param name="key">Id da tarefa (T03) ou nome do repositorio.</param>
  public bool Covers(string key) => _entries.ContainsKey(key);

  /// <summary>Quantidade de itens validos.</summary>
  public int Count => _entries.Count;
}
