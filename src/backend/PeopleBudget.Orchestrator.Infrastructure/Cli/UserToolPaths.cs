using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>
/// Resolve os diretorios das ferramentas instaladas per-user e compoe o PATH
/// aumentado. Node portatil em %LocalAppData%\PeopleBudget\node, .NET SDK local em
/// %LocalAppData%\Microsoft\dotnet, prefixo npm do usuario em %AppData%\npm. A
/// persistencia usa o PATH do USUARIO (HKCU) — nunca o de maquina — para nao exigir
/// admin.
/// </summary>
public sealed class UserToolPaths : IUserToolPaths
{
  private const string PathSeparator = ";";

  public IReadOnlyList<string> ToolDirectories()
  {
    var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    return new[]
    {
      Path.Combine(localAppData, "PeopleBudget", "node"),
      Path.Combine(localAppData, "Microsoft", "dotnet"),
      Path.Combine(localAppData, "Kiro-Cli"),
      Path.Combine(appData, "npm")
    };
  }

  public IReadOnlyList<string> ExistingToolDirectories()
    => ToolDirectories().Where(Directory.Exists).ToList();

  public string ComposePath(string? currentPath)
    => Compose(currentPath, ExistingToolDirectories());

  public void EnsurePersistedOnUserPath()
  {
    var toolDirs = ExistingToolDirectories();
    if (toolDirs.Count == 0) return;

    var current = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
    var composed = Compose(current, toolDirs);
    if (!string.Equals(composed, current, StringComparison.Ordinal))
      Environment.SetEnvironmentVariable("Path", composed, EnvironmentVariableTarget.User);
  }

  /// <summary>Coloca <paramref name="toolDirs"/> na frente de
  /// <paramref name="currentPath"/>, sem duplicar (case-insensitive). Pura e
  /// testavel: nao toca em disco nem em ambiente.</summary>
  public static string Compose(string? currentPath, IReadOnlyList<string> toolDirs)
  {
    var existing = (currentPath ?? string.Empty)
      .Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .ToList();

    var present = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
    var prefix = toolDirs.Where(dir => !string.IsNullOrWhiteSpace(dir) && present.Add(dir)).ToList();

    return string.Join(PathSeparator, prefix.Concat(existing));
  }
}
