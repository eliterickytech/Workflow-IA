using System.Text;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools.ReferenceBaseExport;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Extracao da Base de Referencia direto do banco do produto, com a mesma consulta e o mesmo
/// layout de CSV do worker-product, para quando a exportacao pela tela sai incompleta.
/// Registrada tres vezes, uma por exportacao: massa salarial, pacote "Gente" e pacote "Beneficios".
/// <para>Args: <c>--template-export &lt;id&gt;</c> (ExportQueue cujo ciclo, permissao e filtro serao
/// reaproveitados; Guid ou base64 do binario legado), <c>--out &lt;pasta&gt;</c>, opcionais
/// <c>--start yyyy-MM</c> e <c>--end yyyy-MM</c> (sobrepoem o periodo do modelo) e
/// <c>--mongo-env PROD</c> (prefixo das variaveis <c>MONGO_{AMBIENTE}_*</c>).</para>
/// <para>So le o banco. Exit: 0 ok e conferido; 1 falha ou total divergente; 2 erro de uso.</para>
/// </summary>
public sealed class ReferenceBaseExportTool(
  string name,
  ReferenceBaseExportType exportType,
  string? packageName,
  Func<string, IReferenceBaseExportSource> sourceFactory,
  IClock clock) : ITool
{
  public string Name => name;

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);

    if (!TryParseId(args.Get("template-export"), out var templateId))
      return Usage("--template-export <id do ExportQueue modelo> e obrigatorio (Guid ou base64 do binario legado).");

    var outDir = args.Get("out");
    if (string.IsNullOrWhiteSpace(outDir))
      return Usage("--out <pasta de saida> e obrigatorio.");

    var start = ExportYearMonth.Parse(args.Get("start"));
    var end = ExportYearMonth.Parse(args.Get("end"));
    if ((args.Has("start") && start is null) || (args.Has("end") && end is null))
      return Usage("--start e --end usam o formato yyyy-MM.");

    ReferenceBaseExportResult result;
    try
    {
      var source = sourceFactory(args.GetOr("mongo-env", "PROD"));
      var exporter = new ReferenceBaseExporter(source);
      result = exporter.Export(
        new ReferenceBaseExportRequest(templateId, exportType, packageName, start, end),
        clock.UtcNow.UtcDateTime);
    }
    catch (Exception ex)
    {
      Console.Error.WriteLine($"ERRO: {ex.GetType().Name}: {ex.Message}");
      return ToolExit.Fail;
    }

    Directory.CreateDirectory(outDir);
    var path = Path.Combine(outDir, result.FileName);
    WriteCsv(path, result.Lines);

    Console.WriteLine($"Exportacao: {Name}");
    Console.WriteLine($"Periodo: {result.Start.Month:D2}/{result.Start.Year} a {result.End.Month:D2}/{result.End.Year}");
    foreach (var slice in result.Slices)
      Console.WriteLine($"  fatia {slice.Index,3}: {slice.CostCenters,3} centros de custo | esperado {slice.ExpectedRows,7} | lido {slice.Rows,7}");
    Console.WriteLine($"Centros de custo: {result.CostCenters} em {result.Slices.Count} fatias");
    Console.WriteLine($"Linhas esperadas (TotalProcessing): {result.ExpectedRows}");
    Console.WriteLine($"Linhas gravadas (TotalProcessed):  {result.DataRows}");
    Console.WriteLine($"Arquivo: {path}");

    if (result.DataRows != result.ExpectedRows)
    {
      Console.Error.WriteLine("ERRO: linhas gravadas diferem do total esperado; o arquivo NAO deve ser entregue.");
      return ToolExit.Fail;
    }

    return ToolExit.Ok;
  }

  /// <summary>UTF-8 com BOM, linhas terminadas em CRLF, como os arquivos que o produto entrega.</summary>
  private static void WriteCsv(string path, IReadOnlyList<string> lines)
  {
    using var writer = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    writer.NewLine = ReferenceBaseCsvFormat.LineEnding;
    foreach (var line in lines)
      writer.WriteLine(line);
  }

  /// <summary>Aceita Guid textual ou o base64 do binario legado (subtype 3) que o mongosh mostra.</summary>
  public static bool TryParseId(string? text, out Guid id)
  {
    id = Guid.Empty;
    if (string.IsNullOrWhiteSpace(text))
      return false;
    if (Guid.TryParse(text, out id))
      return true;
    try
    {
      var bytes = Convert.FromBase64String(text.Trim());
      if (bytes.Length != 16)
        return false;
      id = new Guid(bytes);
      return true;
    }
    catch (FormatException)
    {
      return false;
    }
  }

  private static int Usage(string message)
  {
    Console.Error.WriteLine($"uso: {message}");
    return ToolExit.Usage;
  }
}
