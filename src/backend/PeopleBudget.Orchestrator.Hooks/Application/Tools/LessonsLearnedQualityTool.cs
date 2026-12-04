using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida a qualidade do documento de Licoes Aprendidas do PO Final (porta do
/// <c>lessons_learned_quality.py</c>). Exit: 0 valido (pode ter WARN),
/// 1 documento incompleto/reprovado, 2 arquivo nao encontrado ou uso invalido.
/// </summary>
public sealed class LessonsLearnedQualityTool(IProjectPaths paths) : ITool
{
  public string Name => "lessons_learned_quality";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var issue = args.Get("issue");
    if (string.IsNullOrWhiteSpace(issue))
    {
      Console.Error.WriteLine("[ERRO] --issue obrigatorio.");
      return ToolExit.Usage;
    }

    var lessons = args.Get("lessons");
    var relative = string.IsNullOrWhiteSpace(lessons)
      ? $"data/{paths.Slug}/out/{issue}-lessons-learned.md"
      : lessons;

    var path = ValidatorSupport.Resolve(paths, relative);
    var content = ValidatorSupport.ReadOrNull(path);
    if (content is null)
    {
      Console.WriteLine($"[ERRO] documento nao encontrado: {path}");
      Console.WriteLine("       PO Final deve criar antes de chamar Finalizar no Gate Final.");
      return ToolExit.Usage;
    }

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Lessons Learned Quality - {issue}");
    Console.WriteLine($"  Path: {path}");
    Console.WriteLine(bar);
    Console.WriteLine();

    var result = LessonsLearnedQualityRule.Evaluate(content, issue);
    foreach (var line in result.Lines)
      Console.WriteLine(line);

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    if (result.Failed)
    {
      Console.WriteLine("Resultado: FALHA. Licoes Aprendidas incompletas. PO Final deve revisar "
        + "e completar antes de chamar Finalizar.");
      return ToolExit.Fail;
    }
    Console.WriteLine(result.Warned
      ? "Resultado: SUCESSO COM ALERTAS."
      : "Resultado: SUCESSO. Licoes Aprendidas cumprem o template oficial.");
    return ToolExit.Ok;
  }
}
