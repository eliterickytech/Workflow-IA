namespace PeopleBudget.Orchestrator.TestCommon.Golden;

/// <summary>
/// Comparacao de texto contra arquivos golden versionados (Goldens/*.approved.txt).
/// Em divergencia grava um .received.txt no diretorio de output e falha apontando
/// os dois caminhos. A regeneracao do golden e SEMPRE manual (revisar o received
/// e copia-lo para o approved no source do projeto de teste), para que toda
/// mudanca de prompt seja um ato deliberado visivel no diff do commit.
/// </summary>
public static class GoldenAssert
{
  /// <summary>Compara o texto (EOL normalizado para \n) com Goldens/{goldenName}.approved.txt.</summary>
  public static void Matches(string actual, string goldenName)
  {
    var goldenDirectory = Path.Combine(AppContext.BaseDirectory, "Goldens");
    var approvedPath = Path.Combine(goldenDirectory, $"{goldenName}.approved.txt");
    var receivedPath = Path.Combine(goldenDirectory, $"{goldenName}.received.txt");
    var normalizedActual = Normalize(actual);

    if (!File.Exists(approvedPath))
    {
      WriteReceived(receivedPath, normalizedActual);
      throw new GoldenFileException(
        $"Golden ausente: {approvedPath}. Revise o conteudo em {receivedPath} e copie-o manualmente para Goldens/{goldenName}.approved.txt no source do projeto de teste.");
    }

    var expected = Normalize(File.ReadAllText(approvedPath));
    if (string.Equals(expected, normalizedActual, StringComparison.Ordinal))
      return;

    WriteReceived(receivedPath, normalizedActual);
    throw new GoldenFileException(
      $"Texto divergiu do golden {goldenName}.approved.txt.\n{DescribeFirstDifference(expected, normalizedActual)}\nRecebido gravado em: {receivedPath}. Se a mudanca for intencional, atualize o golden manualmente.");
  }

  private static string Normalize(string text) => text.Replace("\r\n", "\n");

  private static void WriteReceived(string path, string content)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, content);
  }

  private static string DescribeFirstDifference(string expected, string actual)
  {
    var expectedLines = expected.Split('\n');
    var actualLines = actual.Split('\n');
    var max = Math.Max(expectedLines.Length, actualLines.Length);

    for (var index = 0; index < max; index++)
    {
      var expectedLine = index < expectedLines.Length ? expectedLines[index] : "<fim do arquivo>";
      var actualLine = index < actualLines.Length ? actualLines[index] : "<fim do arquivo>";
      if (!string.Equals(expectedLine, actualLine, StringComparison.Ordinal))
        return $"Primeira divergencia na linha {index + 1}:\n  esperado: {expectedLine}\n  recebido: {actualLine}";
    }

    return "Conteudo identico linha a linha, mas com tamanhos diferentes.";
  }
}

/// <summary>Falha de comparacao contra um arquivo golden.</summary>
public sealed class GoldenFileException(string message) : Exception(message);
