using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>Apoio comum aos validadores: resolucao de caminho e leitura tolerante.</summary>
internal static class ValidatorSupport
{
  /// <summary>Resolve um caminho: absoluto e usado como esta; relativo casa com a raiz do repo.</summary>
  public static string Resolve(IProjectPaths paths, string path)
    => Path.IsPathRooted(path) ? path : Path.Combine(paths.Root, path);

  /// <summary>Le o arquivo, ou null se ausente/ilegivel (tolerante).</summary>
  public static string? ReadOrNull(string path)
  {
    try { return File.Exists(path) ? File.ReadAllText(path) : null; }
    catch (Exception) { return null; }
  }

  public static string Tag(string status) => status switch
  {
    "ok" => "[OK  ]",
    "warn" => "[WARN]",
    _ => "[FAIL]",
  };
}
