using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

/// <summary>
/// Le os carimbos de tempo do disco (RIC-180): o binario em execucao e o fonte mais
/// recente de <c>src/backend/PeopleBudget.Orchestrator.Hooks</c>. Tolerante a falha
/// — sem fontes acessiveis (binario rodando fora do repo) devolve null e o aviso
/// simplesmente nao dispara.
/// </summary>
public sealed class HooksBuildStamp : IHooksBuild
{
  private const string HooksProjectPath = "src/backend/PeopleBudget.Orchestrator.Hooks";

  private readonly Lazy<DateTime?> _binary = new(ReadBinaryUtc);
  private readonly Lazy<DateTime?> _source = new(ReadNewestSourceUtc);

  public DateTime? BinaryUtc => _binary.Value;
  public DateTime? NewestSourceUtc => _source.Value;

  /// <summary>
  /// Carimbo do ARTEFATO, que e o <c>ma-hooks.dll</c> — nao do executavel do processo.
  ///
  /// <para>A distincao passou a importar na RIC-261. Enquanto o hook era um exe Native AOT,
  /// <c>Environment.ProcessPath</c> apontava para o proprio <c>pb-hooks.exe</c> e os dois eram
  /// a mesma coisa. Com <c>dotnet ma-hooks.dll</c>, o processo e o <c>dotnet.exe</c>: a
  /// comparacao passaria a medir a data em que a Microsoft publicou o runtime contra a data do
  /// fonte dos hooks, e o aviso de "binario defasado" dispararia em TODA sessao, para sempre.
  /// Foi o que aconteceu ao converter — o aviso trazia 2026-04-30, carimbo do <c>dotnet.exe</c>,
  /// com o <c>.dll</c> publicado minutos antes.</para>
  ///
  /// <para>Alarme que soa sempre e alarme que se aprende a ignorar; quando a defasagem fosse
  /// real, ninguem olharia. <c>Assembly.Location</c> aponta para o <c>.dll</c> de verdade.</para>
  /// </summary>
  private static DateTime? ReadBinaryUtc()
  {
    try
    {
      var path = typeof(HooksBuildStamp).Assembly.Location;
      if (string.IsNullOrWhiteSpace(path)) path = Environment.ProcessPath;

      return string.IsNullOrWhiteSpace(path) || !File.Exists(path)
        ? null
        : File.GetLastWriteTimeUtc(path);
    }
    catch (Exception)
    {
      return null;
    }
  }

  private static DateTime? ReadNewestSourceUtc()
  {
    try
    {
      var dir = Path.Combine(
        HookEnvironment.ProjectRoot(),
        HooksProjectPath.Replace('/', Path.DirectorySeparatorChar));
      if (!Directory.Exists(dir)) return null;

      DateTime? newest = null;
      foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
      {
        if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
          continue;

        var written = File.GetLastWriteTimeUtc(file);
        if (newest is null || written > newest) newest = written;
      }
      return newest;
    }
    catch (Exception)
    {
      return null;
    }
  }
}
