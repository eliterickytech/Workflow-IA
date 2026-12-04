namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

/// <summary>
/// Instala os arquivos publicados na pasta de destino sem depender de ela estar livre.
///
/// <para>A ponte <c>mcp-proxy</c> e um processo de vida longa: fica no ar enquanto a CLI
/// estiver aberta, e o <c>dotnet</c> mantem aberto o <c>ma-hooks.dll</c> que a carregou. Um
/// publish direto na pasta tenta SOBRESCREVER esse arquivo, o Windows recusa, e os guardrails
/// seguem com o binario antigo - com um aviso que ninguem le no meio da subida dos servicos.</para>
///
/// <para>Arquivo em uso nao pode ser sobrescrito, mas pode ser RENOMEADO. Por isso o que nao
/// der para sobrescrever e posto de lado com outro nome e o novo entra no lugar: o processo
/// antigo continua com o arquivo que ja tinha aberto, e toda execucao seguinte pega o novo.</para>
/// </summary>
public static class PublishedFilesInstaller
{
  /// <summary>Marca dos arquivos postos de lado; a proxima instalacao os apaga.</summary>
  public const string SetAsideMarker = ".old-";

  /// <summary>Copia o conteudo de <paramref name="staging"/> para <paramref name="target"/>.</summary>
  /// <param name="staging">Pasta com o publish recem-gerado.</param>
  /// <param name="target">Pasta de onde os harnesses executam o binario.</param>
  /// <returns>Quantos arquivos foram postos de lado por estarem em uso.</returns>
  public static int Install(string staging, string target)
  {
    Directory.CreateDirectory(target);
    RemoveSetAside(target);

    var setAside = 0;

    foreach (var source in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
    {
      var destination = Path.Combine(target, Path.GetRelativePath(staging, source));
      Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

      if (File.Exists(destination) && SameContent(source, destination))
        continue;

      try
      {
        File.Copy(source, destination, overwrite: true);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        File.Move(destination, destination + SetAsideMarker + Guid.NewGuid().ToString("N"));
        File.Copy(source, destination, overwrite: false);
        setAside++;
      }
    }

    return setAside;
  }

  /// <summary>Apaga o que instalacoes anteriores puseram de lado. O que ainda estiver em uso
  /// fica para a proxima vez.</summary>
  /// <param name="target">Pasta de destino.</param>
  private static void RemoveSetAside(string target)
  {
    foreach (var stale in Directory.EnumerateFiles(target, "*" + SetAsideMarker + "*", SearchOption.AllDirectories))
    {
      try
      {
        File.Delete(stale);
      }
      catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
      {
        continue;
      }
    }
  }

  private static bool SameContent(string left, string right)
  {
    if (new FileInfo(left).Length != new FileInfo(right).Length)
      return false;

    try
    {
      return File.ReadAllBytes(left).AsSpan().SequenceEqual(File.ReadAllBytes(right));
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      return false;
    }
  }
}
