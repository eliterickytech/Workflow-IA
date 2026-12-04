using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida os 4 docs SDD (porta do <c>sdd_completeness.py</c>). Exit: 0 completo
/// (pode ter WARN), 1 algum doc reprovou, 2 output-dir inexistente/uso.
/// </summary>
public sealed class SddCompletenessTool(IProjectPaths paths) : ITool
{
  public string Name => "sdd_completeness";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var issue = args.Get("issue");
    var outputDir = args.Get("output-dir");
    if (string.IsNullOrWhiteSpace(issue) || string.IsNullOrWhiteSpace(outputDir))
    {
      Console.Error.WriteLine("[ERRO] --issue e --output-dir sao obrigatorios.");
      return ToolExit.Usage;
    }

    var dir = ValidatorSupport.Resolve(paths, outputDir);
    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Validacao de Completude SDD - ISSUE {issue}");
    Console.WriteLine($"  Pasta: {dir}");
    Console.WriteLine(bar);
    Console.WriteLine();

    if (!Directory.Exists(dir))
    {
      Console.WriteLine($"  [ERRO] output-dir inexistente: {dir}");
      return ToolExit.Usage;
    }

    var anyFail = false;
    var expected = File.Exists(Path.Combine(dir, "tecnico.md"))
      ? SddCompletenessRule.TechnicalDocs : SddCompletenessRule.ExpectedDocs;
    foreach (var (doc, sections) in expected)
    {
      var content = ValidatorSupport.ReadOrNull(Path.Combine(dir, doc));
      var f = SddCompletenessRule.CheckDoc(doc, content, issue, sections);
      if (f.Status == "fail") anyFail = true;

      Console.WriteLine($"  {ValidatorSupport.Tag(f.Status)} {doc,-18}");
      foreach (var msg in f.Messages)
        Console.WriteLine($"         {msg}");
      if (f.SectionsEvaluated)
        Console.WriteLine($"         secoes presentes: {f.SectionsFound} de {f.SectionsTotal}");
      Console.WriteLine();
    }

    Console.WriteLine(new string('-', 70));
    Console.WriteLine(anyFail
      ? "Resultado: FALHA. SDD incompleto. Preencher os pontos faltantes antes de prosseguir."
      : "Resultado: SUCESSO. Refinamento completo.");
    return anyFail ? ToolExit.Fail : ToolExit.Ok;
  }
}
