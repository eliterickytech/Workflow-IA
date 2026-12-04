using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Coverage;

/// <summary>
/// Workspace em memoria do gate de cobertura: arquivos com conteudo e mtime, repositorios do
/// config local e a raiz do workflow-ai. Nada toca o disco.
/// </summary>
internal sealed class InMemoryWorkspace : IWorkspace
{
  private readonly Dictionary<string, (string Content, DateTime At)> _files = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<string, string> _repos = new(StringComparer.OrdinalIgnoreCase);

  public string ProjectRoot { get; } = Path.GetFullPath(@"C:\ws\hr-workflow-ai");

  public string Slug => "hr-peoplebudget";

  /// <summary>Pasta de artefatos da ISSUE.</summary>
  public string OutDir(string issue) => Path.Combine(ProjectRoot, "data", Slug, "out", issue);

  /// <summary>Cadastra um repositorio irmao e devolve o caminho dele.</summary>
  public string AddRepo(string name)
  {
    var path = Path.GetFullPath(Path.Combine(ProjectRoot, "..", name));
    _repos[name] = path;
    Write(Path.Combine(path, ".git", "HEAD"), "ref: refs/heads/x", DateTime.UtcNow);
    return path;
  }

  public void Write(string path, string content, DateTime at) => _files[Path.GetFullPath(path)] = (content, at);

  public string? ReadFile(string absolutePath)
    => _files.TryGetValue(Path.GetFullPath(absolutePath), out var f) ? f.Content : null;

  public bool FileExists(string absolutePath) => _files.ContainsKey(Path.GetFullPath(absolutePath));

  public long FileSize(string absolutePath) => ReadFile(absolutePath)?.Length ?? 0;

  public bool DirectoryExists(string absolutePath)
  {
    var dir = Path.GetFullPath(absolutePath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    return _files.Keys.Any(k => k.StartsWith(dir, StringComparison.OrdinalIgnoreCase));
  }

  public IReadOnlyList<string> ListFiles(string absoluteDir, string pattern) => [];


  public string? FindMemoryDir() => null;

  public IReadOnlyDictionary<string, string> ProjectRepositories() => _repos;

  public DateTime? LastWriteUtc(string absolutePath)
    => _files.TryGetValue(Path.GetFullPath(absolutePath), out var f) ? f.At : null;

  public bool WriteFile(string absolutePath, string content)
  {
    Write(absolutePath, content, DateTime.UtcNow);
    return true;
  }
}

/// <summary>Execucao ativa com flags em memoria (o anti-loop grava e le flags).</summary>
internal sealed class InMemoryExecutionState(string? issue) : IExecutionState
{
  private readonly Dictionary<string, string?> _flags = new(StringComparer.Ordinal);

  public bool HasActiveExecution => issue is not null;
  public string? ActiveIssue => issue;
  public string? ActiveAgent => null;
  public string? ExecutionId => "exec-1";
  public string? SessionId => "s";
  public string? CurrentStepOrder => null;
  public bool CurrentStepOpen => false;
  public bool ReadyToClose => false;
  public double? FileAgeHours => 0;

  public string? GetFlag(string key) => _flags.TryGetValue(key, out var v) ? v : null;

  public bool SetFlag(string key, string? value)
  {
    _flags[key] = value;
    return true;
  }
}
