using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

/// <summary>
/// Roda os testes do orquestrador com cobertura e gera um relatorio HTML mesclado
/// (ex-tests/coverage.ps1, migrado p/ C#). Rodar da raiz do repo:
/// <code>dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- coverage [flags]</code>
/// Flags: --unit-only | --project &lt;Nome&gt; | --open | --no-report | --report-only.
/// ReportGenerator resolvido do PATH ou de storage/tools/. Os projetos Infrastructure/
/// Integration sobem um mongod real (Mongo2Go).
/// </summary>
public static class CoverageRunner
{
  private static readonly (string Short, string Project, bool NeedsDb)[] Projects =
  [
    ("Domain",         "PeopleBudget.Orchestrator.Domain.UnitTests",         false),
    ("Application",    "PeopleBudget.Orchestrator.Application.UnitTests",    false),
    ("AgentFramework", "PeopleBudget.Orchestrator.AgentFramework.UnitTests", false),
    ("Hooks",          "PeopleBudget.Orchestrator.Hooks.UnitTests",          false),
    ("Infrastructure", "PeopleBudget.Orchestrator.Infrastructure.UnitTests", true),
    ("Integration",    "PeopleBudget.Orchestrator.IntegrationTests",         true),
  ];

  /// <summary>Executa coleta + relatorio conforme as flags. Retorna 0 em sucesso.</summary>
  public static int Run(string[] args)
  {
    bool unitOnly = false, open = false, noReport = false, reportOnly = false;
    string? project = null;
    for (var i = 0; i < args.Length; i++)
    {
      switch (args[i])
      {
        case "--unit-only": unitOnly = true; break;
        case "--open": open = true; break;
        case "--no-report": noReport = true; break;
        case "--report-only": reportOnly = true; break;
        case "--project":
          if (i + 1 >= args.Length) { Console.Error.WriteLine("coverage: --project exige um nome."); return 1; }
          project = args[++i];
          break;
        default:
          Console.Error.WriteLine($"coverage: flag desconhecida '{args[i]}'. Use --unit-only|--project <Nome>|--open|--no-report|--report-only.");
          return 1;
      }
    }

    var root = BuildEnvironment.FindRepoRoot();
    if (root is null)
    {
      Console.Error.WriteLine($"coverage: raiz do repo nao encontrada (marcador '{BuildEnvironment.RepoRootMarker}').");
      return 1;
    }

    var testsDir = Path.Combine(root, "tests");
    var covDir = Path.Combine(root, "storage", "coverage");
    var reportDir = Path.Combine(covDir, "report");
    var runSettings = Path.Combine(root, "coverlet.runsettings");

    List<(string Short, string Project, bool NeedsDb)> selected;
    if (project is not null)
    {
      var index = Array.FindIndex(Projects, p => string.Equals(p.Short, project, StringComparison.OrdinalIgnoreCase));
      if (index < 0)
      {
        Console.Error.WriteLine($"coverage: projeto '{project}' invalido. Validos: {string.Join(", ", Projects.Select(p => p.Short))}.");
        return 1;
      }
      selected = [Projects[index]];
    }
    else if (unitOnly)
      selected = Projects.Where(p => !p.NeedsDb).ToList();
    else
      selected = [.. Projects];

    if (!reportOnly)
    {
      Directory.CreateDirectory(covDir);
      var failures = Collect(selected, testsDir, covDir, runSettings);
      if (failures > 0)
        Console.WriteLine($"\n[aviso] {failures} projeto(s) com falhas/skips. Veja o log acima.");
    }

    if (!noReport)
      BuildReport(selected, root, covDir, reportDir, open);

    return 0;
  }

  private static int Collect(
    List<(string Short, string Project, bool NeedsDb)> selected, string testsDir, string covDir, string runSettings)
  {
    if (!File.Exists(runSettings))
    {
      Console.Error.WriteLine($"coverlet.runsettings nao encontrado em {runSettings}");
      return 1;
    }

    var failures = 0;
    foreach (var (shortName, proj, _) in selected)
    {
      var projDir = Path.Combine(testsDir, proj);
      if (!Directory.Exists(projDir))
      {
        Console.WriteLine($"[skip] projeto nao encontrado: {projDir}");
        continue;
      }

      var outDir = Path.Combine(covDir, shortName);
      if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
      Directory.CreateDirectory(outDir);

      Console.WriteLine($"\n>>> dotnet test {projDir}");
      var code = BuildEnvironment.Run("dotnet", null,
        "test", projDir, "--settings", runSettings, "--results-directory", outDir, "--nologo");
      if (code != 0)
      {
        failures++;
        Console.WriteLine($"[aviso] '{shortName}' terminou com exit {code} (falhas/skips). Cobertura mesmo assim coletada.");
      }
    }

    return failures;
  }

  private static void BuildReport(
    List<(string Short, string Project, bool NeedsDb)> selected, string root, string covDir, string reportDir, bool open)
  {
    var reports = selected
      .Select(s => Path.Combine(covDir, s.Short))
      .Where(Directory.Exists)
      .SelectMany(dir => Directory.EnumerateFiles(dir, "coverage.cobertura.xml", SearchOption.AllDirectories))
      .ToList();

    if (reports.Count == 0)
    {
      Console.WriteLine("[erro] nenhum coverage.cobertura.xml encontrado. A coleta rodou?");
      return;
    }

    var reportGenerator = FindReportGenerator(root);
    if (reportGenerator is null)
    {
      Console.WriteLine($"\n[info] ReportGenerator nao instalado. Cobertura coletada em {covDir}.\n"
        + "Instale com:\n  dotnet tool install --global dotnet-reportgenerator-globaltool\n"
        + "e rode de novo com --report-only.");
      return;
    }

    if (Directory.Exists(reportDir)) Directory.Delete(reportDir, recursive: true);
    var reportsArg = string.Join(';', reports);
    BuildEnvironment.Run(reportGenerator, null,
      $"-reports:{reportsArg}", $"-targetdir:{reportDir}", "-reporttypes:Html;TextSummary");

    var summary = Path.Combine(reportDir, "Summary.txt");
    if (File.Exists(summary))
    {
      Console.WriteLine("\n===== RESUMO DE COBERTURA =====");
      foreach (var line in File.ReadLines(summary))
      {
        var isGlobal = line.Contains("Line coverage", StringComparison.Ordinal)
          || line.Contains("Covered lines", StringComparison.Ordinal)
          || line.Contains("Coverable lines", StringComparison.Ordinal);
        var isAssembly = line.StartsWith("PeopleBudget.Orchestrator.", StringComparison.Ordinal);
        if (isGlobal || isAssembly) Console.WriteLine(line);
      }
      Console.WriteLine($"\nHTML: {Path.Combine(reportDir, "index.html")}");
    }

    if (open) OpenInBrowser(Path.Combine(reportDir, "index.html"));
  }

  private static string? FindReportGenerator(string root)
  {
    var exeName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "reportgenerator.exe" : "reportgenerator";

    var pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
    foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
      string candidate;
      try { candidate = Path.Combine(dir, exeName); }
      catch { continue; }
      if (File.Exists(candidate)) return candidate;
    }

    var local = Path.Combine(root, "storage", "tools", exeName);
    return File.Exists(local) ? local : null;
  }

  private static void OpenInBrowser(string path)
  {
    try
    {
      using var _ = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    catch (Exception ex)
    {
      Console.WriteLine($"[info] nao consegui abrir o HTML automaticamente ({ex.Message}). Abra: {path}");
    }
  }
}
