namespace PeopleBudget.Orchestrator.Shared.IO;

/// <summary>
/// Localizador UNICO da raiz do repositorio hub (hr-workflow-ai): o diretorio que contem
/// <c>AGENTS.md</c> + <c>.ai/</c>. Substitui as copias que viviam em CliHub,
/// WorkspaceResolver e FolderDocumentIndexer — que ja tinham
/// divergido (a do CliHub nao sondava o diretorio do executavel e falhava quando a API
/// subia com cwd fora do repo).
///
/// <para>Sondagem padrao: cwd do processo e <see cref="AppContext.BaseDirectory"/> (a
/// versao mais completa entre as copias). A partir de cada semente, sobe a arvore de
/// diretorios ate encontrar os dois marcadores. Sementes customizadas entram pelo
/// overload com parametros — util em testes e em cenarios com raiz conhecida.</para>
/// </summary>
public static class RepositoryRootLocator
{
  /// <summary>Arquivo-marcador da raiz: o wrapper do Claude, versionado. O AGENTS.md nao serve de
  /// marcador porque e projecao do banco e so existe depois da Sincronizacao do Ambiente.</summary>
  public const string MarkerFile = "CLAUDE.md";

  /// <summary>Diretorio-marcador da raiz (knowledge base multi-LLM).</summary>
  public const string MarkerDirectory = ".ai";

  /// <summary>Sobe a arvore a partir do cwd do processo e do diretorio do executavel,
  /// retornando a primeira raiz encontrada; null quando nenhuma semente leva a raiz.</summary>
  public static string? TryLocate()
    => TryLocate(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);

  /// <summary>Sobe a arvore a partir de cada semente informada, na ordem, retornando a
  /// primeira raiz encontrada; sementes nulas/vazias sao ignoradas.</summary>
  public static string? TryLocate(params string?[] probeDirectories)
  {
    foreach (var probe in probeDirectories)
    {
      for (var current = NormalizeProbe(probe);
           !string.IsNullOrWhiteSpace(current);
           current = Path.GetDirectoryName(current))
      {
        if (IsRepositoryRoot(current)) return current;
      }
    }

    return null;
  }

  /// <summary>True quando o diretorio contem os dois marcadores da raiz.</summary>
  public static bool IsRepositoryRoot(string directory)
    => File.Exists(Path.Combine(directory, MarkerFile))
    && Directory.Exists(Path.Combine(directory, MarkerDirectory));

  /// <summary>Semente valida = caminho nao vazio, sem separador final (com ele o mesmo
  /// diretorio seria checado duas vezes na subida — <c>C:\x\</c> e depois <c>C:\x</c>).
  /// A raiz do volume e preservada pelo proprio
  /// <see cref="Path.TrimEndingDirectorySeparator(string)"/>.</summary>
  private static string? NormalizeProbe(string? probe)
    => string.IsNullOrWhiteSpace(probe)
      ? null
      : Path.TrimEndingDirectorySeparator(probe.Trim());
}
