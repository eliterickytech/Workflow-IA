using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

/// <summary>
/// Helpers compartilhados das ferramentas de build/test em C# (ex-scripts .ps1):
/// localizar a raiz do repo e rodar processos.
/// </summary>
public static class BuildEnvironment
{
  /// <summary>
  /// Marcador de raiz do repo: o arquivo da solucao.
  ///
  /// <para>Era <c>.ai/hooks</c> ate a RIC-261, e isso estava quebrado de duas formas.
  /// A pasta e GITIGNORED, entao num clone novo ela nao existe e a raiz nunca era
  /// encontrada — o publish morria com "raiz do repo nao encontrada" antes da primeira
  /// execucao. E num worktree sob <c>.claude/worktrees/</c>, a busca subia alem do
  /// worktree e achava o <c>.ai/hooks</c> do repo PAI: o publish rodava contra o
  /// projeto errado e escrevia no lugar errado, em silencio.</para>
  ///
  /// <para>O <c>.sln</c> nao tem nenhum dos dois defeitos: e versionado, existe em todo
  /// clone e em todo worktree, e mora exatamente na raiz.</para>
  /// </summary>
  public const string RepoRootMarker = "PeopleBudget.Orchestrator.sln";

  /// <summary>Troca '/' pelo separador do SO (paths declarados com '/').</summary>
  public static string Localize(string relative) => relative.Replace('/', Path.DirectorySeparatorChar);

  /// <summary>Sobe do binario e do cwd ate achar a pasta que contem o marcador.</summary>
  public static string? FindRepoRoot()
  {
    foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
    {
      for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
      {
        if (File.Exists(Path.Combine(dir.FullName, Localize(RepoRootMarker))))
          return dir.FullName;
      }
    }
    return null;
  }

  /// <summary>Roda um processo herdando o console; retorna o exit code (ou 1 se nao iniciar).</summary>
  public static int Run(string fileName, string? workingDirectory, params string[] arguments)
  {
    var startInfo = new ProcessStartInfo(fileName)
    {
      WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
      UseShellExecute = false,
    };
    foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

    using var process = Process.Start(startInfo);
    if (process is null)
    {
      Console.Error.WriteLine($"nao foi possivel iniciar '{fileName}'.");
      return 1;
    }

    process.WaitForExit();
    return process.ExitCode;
  }
}
