namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Acha o arquivo em que a CLI grava a sessao, quando o payload do hook nao traz o caminho.
///
/// <para>Claude Code manda <c>transcript_path</c> em todo evento. Codex e Gemini tambem mandam nas
/// versoes com hooks, mas o Copilot nao manda caminho nenhum, so o <c>sessionId</c>. Nesses casos o
/// arquivo e procurado onde a propria CLI grava, pelo id da sessao:</para>
/// <list type="bullet">
/// <item>Copilot: <c>$COPILOT_HOME|~/.copilot/session-state/&lt;id&gt;/events.jsonl</c> (ou
/// <c>&lt;id&gt;.jsonl</c> nas versoes antigas).</item>
/// <item>Codex: <c>$CODEX_HOME|~/.codex/sessions/**/rollout-*-&lt;id&gt;.jsonl</c>.</item>
/// <item>Gemini: <c>~/.gemini/tmp/*/chats/session-*-&lt;8 primeiros do id&gt;.json[l]</c>, conferindo
/// o id dentro do arquivo.</item>
/// </list>
/// <para>Nunca lanca: sem arquivo, devolve nulo e a etapa vai como "nao medido".</para>
/// </summary>
/// <param name="homeDirectory">Pasta do usuario; nulo usa a do sistema. Existe para teste.</param>
/// <param name="environment">Leitura de variavel de ambiente; nulo usa a do processo. Existe para teste.</param>
public sealed class CliSessionLocator(string? homeDirectory = null, Func<string, string?>? environment = null)
{
  private readonly string _home = homeDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  private readonly Func<string, string?> _env = environment ?? Environment.GetEnvironmentVariable;

  /// <summary>
  /// Caminho do arquivo da sessao: o informado pelo payload, quando houver; senao o achado pelo id.
  /// </summary>
  /// <param name="transcriptPath">transcript_path do payload.</param>
  /// <param name="sessionId">Id da sessao da CLI.</param>
  public string? Locate(string? transcriptPath, string? sessionId)
  {
    if (!string.IsNullOrWhiteSpace(transcriptPath)) return transcriptPath;
    if (string.IsNullOrWhiteSpace(sessionId)) return null;

    var id = sessionId.Trim();
    if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..", StringComparison.Ordinal))
      return null;

    try
    {
      return Copilot(id) ?? Codex(id) ?? Gemini(id);
    }
    catch (Exception)
    {
      return null;
    }
  }

  private string Root(string variable, string folder)
    => _env(variable) is { Length: > 0 } custom ? custom : Path.Combine(_home, folder);

  private string? Copilot(string id)
  {
    var root = Path.Combine(Root("COPILOT_HOME", ".copilot"), "session-state");
    var current = Path.Combine(root, id, "events.jsonl");
    if (File.Exists(current)) return current;
    var legacy = Path.Combine(root, $"{id}.jsonl");
    return File.Exists(legacy) ? legacy : null;
  }

  private string? Codex(string id)
  {
    var root = Root("CODEX_HOME", ".codex");
    foreach (var folder in new[] { "sessions", "archived_sessions" })
    {
      var dir = Path.Combine(root, folder);
      if (!Directory.Exists(dir)) continue;
      var found = new DirectoryInfo(dir)
        .EnumerateFiles($"rollout-*{id}.jsonl", SearchOption.AllDirectories)
        .OrderByDescending(f => f.LastWriteTimeUtc)
        .FirstOrDefault();
      if (found is not null) return found.FullName;
    }
    return null;
  }

  private string? Gemini(string id)
  {
    var tmp = Path.Combine(_home, ".gemini", "tmp");
    if (!Directory.Exists(tmp)) return null;

    var shortId = id.Length > 8 ? id[..8] : id;
    return new DirectoryInfo(tmp)
      .EnumerateDirectories()
      .Select(project => Path.Combine(project.FullName, "chats"))
      .Where(Directory.Exists)
      .SelectMany(chats => new DirectoryInfo(chats).EnumerateFiles($"session-*-{shortId}.json*"))
      .OrderByDescending(f => f.LastWriteTimeUtc)
      .Where(f => MentionsSession(f.FullName, id))
      .Select(f => f.FullName)
      .FirstOrDefault();
  }

  private static bool MentionsSession(string path, string id)
  {
    try
    {
      using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      using var reader = new StreamReader(stream);
      var buffer = new char[4096];
      var read = reader.Read(buffer, 0, buffer.Length);
      return new string(buffer, 0, read).Contains(id, StringComparison.OrdinalIgnoreCase);
    }
    catch (Exception)
    {
      return false;
    }
  }
}
