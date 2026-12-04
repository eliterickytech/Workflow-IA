using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Scope;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Le os docs do workflow em data/{slug}/out/{issue}/ (fallback data/out/{issue}/) e junta os paths citados
/// (servico compartilhado por file_scope_guard e prettier_pollution_detector).
/// </summary>
public sealed class ScopeDocs(IWorkspace workspace)
{
  public HashSet<string> Collect(string issue, IReadOnlyList<string>? docNames = null)
  {
    var scope = new HashSet<string>(StringComparer.Ordinal);
    var outDir = OutDir(issue);
    if (outDir is null) return scope;

    var technical = workspace.ReadFile(Path.Combine(outDir, "tecnico.md"));
    if (technical is not null)
      return ScopeMatcher.ExtractReferencedPaths(technical);

    foreach (var name in docNames ?? ScopeMatcher.ScopeDocNames)
    {
      var text = workspace.ReadFile(Path.Combine(outDir, name));
      if (text is not null)
        scope.UnionWith(ScopeMatcher.ExtractReferencedPaths(text));
    }
    return scope;
  }

  /// <summary>Pasta de artefatos da ISSUE: data/{slug}/out/{issue}, com fallback legado
  /// data/out/{issue}. Null quando nenhuma existe.</summary>
  /// <param name="issue">Chave da ISSUE.</param>
  public string? OutDir(string issue)
  {
    var outDir = Path.Combine(workspace.ProjectRoot, "data", workspace.Slug, "out", issue);
    if (workspace.DirectoryExists(outDir)) return outDir;
    outDir = Path.Combine(workspace.ProjectRoot, "data", "out", issue);
    return workspace.DirectoryExists(outDir) ? outDir : null;
  }
}
