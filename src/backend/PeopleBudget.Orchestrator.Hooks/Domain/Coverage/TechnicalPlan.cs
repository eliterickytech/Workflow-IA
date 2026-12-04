using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Arquivo ou pasta citado no tecnico.md, com o repositorio (subprojeto) dono.</summary>
/// <param name="Repo">Subprojeto/repositorio; null quando o documento nao permite saber.</param>
/// <param name="Path">Caminho como citado, normalizado com <c>/</c> e sem <c>./</c> inicial.</param>
public sealed record PlannedFile(string? Repo, string Path)
{
  /// <summary>Nome curto para mensagem: o ultimo segmento do caminho.</summary>
  public string DisplayName => Path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? Path;
}

/// <summary>Tarefa <c>Tnn</c> do tecnico.md com os repositorios e arquivos que ela cita.</summary>
/// <param name="Id">Identificador em caixa alta (T01).</param>
/// <param name="Text">Texto da tarefa, sem quebras.</param>
/// <param name="Repos">Repositorios ligados a tarefa (citados no texto ou donos dos arquivos).</param>
/// <param name="Files">Arquivos/pastas citados pela tarefa.</param>
public sealed record PlannedTask(string Id, string Text, IReadOnlyList<string> Repos, IReadOnlyList<PlannedFile> Files)
{
  /// <summary>Tarefa sem arquivo nem repositorio (ex.: "validar ponta a ponta"): o diff nao
  /// prova nem desmente, entao ela nao entra na cobertura deterministica.</summary>
  public bool IsCheckable => Files.Count > 0 || Repos.Count > 0;
}

/// <summary>
/// O que o tecnico.md manda fazer, lido de forma deterministica: os subprojetos e caminhos de
/// <c>## Onde alterar</c> e as tarefas de <c>## Tarefas</c>, no formato do template
/// <c>.ai/_shared/templates/spec-assistant/result/tecnico.md</c> (o mesmo que o
/// <see cref="SddCompletenessRule"/> cobra).
///
/// <para>Formato reconhecido:</para>
/// <code>
/// ## Onde alterar
/// - **hr-peoplebudget-management** - `Pasta/Arquivo.cs`
/// ## Tarefas
/// - **T01** - Fazer X em `Arquivo.cs`. Aceite: ...
/// </code>
///
/// <para>A tarefa cita arquivo por caminho (`a/b.cs`), por nome (`b.cs`) ou pelo nome do tipo
/// sem extensao (`ClasseX`): os dois ultimos sao resolvidos contra os caminhos de "Onde alterar",
/// que dizem o repositorio. Nome de repositorio no texto da tarefa tambem a liga ao repositorio.
/// Documento legado, sem as duas secoes, devolve plano vazio e a cobertura nao se aplica.</para>
/// </summary>
public sealed partial record TechnicalPlan(
  IReadOnlyList<string> Repos,
  IReadOnlyList<PlannedFile> Locations,
  IReadOnlyList<PlannedTask> Tasks)
{
  /// <summary>Plano sem tarefas.</summary>
  public static TechnicalPlan Empty { get; } = new([], [], []);

  [GeneratedRegex(@"^\s*[-*]\s*\*\*(?<repo>[^*]+)\*\*\s*[-:–—]?\s*(?<rest>.*)$")]
  private static partial Regex LocationLineRegex();

  [GeneratedRegex(@"^\s*(?:[-*]\s*)?(?:\*\*)?(?<id>[Tt]\d{1,3})(?:\*\*)?\s*[-:.–—]")]
  private static partial Regex TaskStartRegex();

  [GeneratedRegex(@"`([^`\n]+)`")]
  private static partial Regex CodeSpanRegex();

  [GeneratedRegex(@"\.[A-Za-z0-9]{1,8}$")]
  private static partial Regex ExtensionRegex();

  /// <summary>Le o tecnico.md.</summary>
  /// <param name="text">Conteudo do documento.</param>
  /// <param name="knownRepos">Repositorios do projeto (config local), para reconhecer o nome do
  /// repositorio no texto e no primeiro segmento de um caminho.</param>
  public static TechnicalPlan Parse(string? text, IEnumerable<string>? knownRepos = null)
  {
    if (string.IsNullOrWhiteSpace(text)) return Empty;

    var known = new HashSet<string>(knownRepos ?? [], StringComparer.OrdinalIgnoreCase);
    var locations = ParseLocations(MarkdownSectionParser.SectionBody(text, "Onde alterar"), known);
    var repos = locations.Select(l => l.Repo).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    known.UnionWith(repos);

    var tasks = ParseTasks(MarkdownSectionParser.SectionBody(text, "Tarefas"), locations, known, repos);
    foreach (var repo in tasks.SelectMany(t => t.Repos))
    {
      if (!repos.Contains(repo, StringComparer.OrdinalIgnoreCase)) repos.Add(repo);
    }
    return new TechnicalPlan(repos, locations, tasks);
  }

  /// <summary>Tarefas ligadas ao repositorio.</summary>
  /// <param name="repo">Nome do repositorio.</param>
  public IReadOnlyList<PlannedTask> TasksOf(string repo)
    => Tasks.Where(t => t.Repos.Contains(repo, StringComparer.OrdinalIgnoreCase)).ToList();

  private static List<PlannedFile> ParseLocations(string? body, HashSet<string> known)
  {
    var result = new List<PlannedFile>();
    if (body is null) return result;

    foreach (var line in body.Replace("\r\n", "\n").Split('\n'))
    {
      var match = LocationLineRegex().Match(line);
      if (match.Success)
      {
        var repo = match.Groups["repo"].Value.Trim();
        var spans = CodeSpans(match.Groups["rest"].Value).Where(LooksLikePath).ToList();
        if (spans.Count == 0) result.Add(new PlannedFile(repo, string.Empty));
        foreach (var span in spans) result.Add(new PlannedFile(repo, Normalize(span)));
        continue;
      }

      if (line.Length > 0 && char.IsWhiteSpace(line[0])) continue;
      foreach (var span in CodeSpans(line).Where(LooksLikePath))
      {
        var path = Normalize(span);
        var first = path.Split('/')[0];
        result.Add(known.Contains(first)
          ? new PlannedFile(first, path[(first.Length + 1)..])
          : new PlannedFile(null, path));
      }
    }
    return result.Where(l => l.Repo is not null || l.Path.Length > 0).ToList();
  }

  private static List<PlannedTask> ParseTasks(
    string? body, List<PlannedFile> locations, HashSet<string> known, List<string> planRepos)
  {
    var tasks = new List<PlannedTask>();
    if (body is null) return tasks;

    string? currentId = null;
    var buffer = new List<string>();
    foreach (var line in body.Replace("\r\n", "\n").Split('\n'))
    {
      var match = TaskStartRegex().Match(line);
      if (match.Success)
      {
        Flush();
        currentId = match.Groups["id"].Value.ToUpperInvariant();
      }
      if (currentId is not null && line.Trim().Length > 0) buffer.Add(line.Trim());
    }
    Flush();
    return tasks;

    void Flush()
    {
      if (currentId is not null && tasks.All(t => t.Id != currentId))
        tasks.Add(BuildTask(currentId, string.Join(" ", buffer), locations, known, planRepos));
      buffer.Clear();
    }
  }

  private static PlannedTask BuildTask(
    string id, string text, List<PlannedFile> locations, HashSet<string> known, List<string> planRepos)
  {
    var mentioned = known
      .Where(repo => Regex.IsMatch(text, $@"(?<![\w-]){Regex.Escape(repo)}(?![\w-])", RegexOptions.IgnoreCase))
      .ToList();

    var files = new List<PlannedFile>();
    foreach (var span in CodeSpans(text))
    {
      if (span.Any(char.IsWhiteSpace) || span.IndexOfAny(['?', '=', '(', ')', '<', '>']) >= 0) continue;
      var token = Normalize(span);
      if (token.Length == 0) continue;

      var resolved = locations.Where(l => l.Path.Length > 0 && CitesSame(token, l.Path)).ToList();
      if (resolved.Count > 0)
      {
        files.AddRange(resolved);
        continue;
      }
      if (!LooksLikePath(span)) continue;

      var first = token.Split('/')[0];
      if (known.Contains(first) && token.Length > first.Length + 1)
      {
        files.Add(new PlannedFile(first, token[(first.Length + 1)..]));
        continue;
      }

      var owner = mentioned.Count == 1 ? mentioned[0] : planRepos.Count == 1 ? planRepos[0] : null;
      files.Add(new PlannedFile(owner, token));
    }

    var distinctFiles = files.Distinct().ToList();
    var repos = mentioned
      .Concat(distinctFiles.Select(f => f.Repo).OfType<string>())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
    return new PlannedTask(id, text, repos, distinctFiles);
  }

  /// <summary>O token da tarefa e a entrada de "Onde alterar" falam do mesmo arquivo/pasta:
  /// caminho igual ou sufixo, mesmo nome de arquivo, nome do tipo sem extensao ou um segmento
  /// de pasta.</summary>
  private static bool CitesSame(string token, string location)
  {
    if (string.Equals(token, location, StringComparison.OrdinalIgnoreCase)) return true;
    if (token.Contains('/'))
      return location.EndsWith("/" + token, StringComparison.OrdinalIgnoreCase)
        || token.EndsWith("/" + location, StringComparison.OrdinalIgnoreCase);

    var segments = location.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length == 0) return false;
    var last = segments[^1];
    if (string.Equals(last, token, StringComparison.OrdinalIgnoreCase)) return true;
    if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(last), token, StringComparison.OrdinalIgnoreCase)
      && ExtensionRegex().IsMatch(last)) return true;
    return segments.Any(s => string.Equals(s, token, StringComparison.OrdinalIgnoreCase));
  }

  private static IEnumerable<string> CodeSpans(string text)
    => CodeSpanRegex().Matches(text).Select(m => m.Groups[1].Value.Trim());

  private static bool LooksLikePath(string span)
    => !span.Any(char.IsWhiteSpace) && (span.Contains('/') || span.Contains('\\') || ExtensionRegex().IsMatch(span));

  private static string Normalize(string path)
  {
    var norm = path.Trim().Replace('\\', '/');
    while (norm.StartsWith("./", StringComparison.Ordinal) || norm.StartsWith("../", StringComparison.Ordinal))
      norm = norm[(norm.IndexOf('/') + 1)..];
    return norm.TrimStart('/').TrimEnd('/');
  }
}
