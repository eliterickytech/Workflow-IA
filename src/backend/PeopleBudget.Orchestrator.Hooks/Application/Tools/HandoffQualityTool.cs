using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida um handoff entre agentes (porta do <c>handoff_quality.py</c>). Exit:
/// 0 valido (pode ter WARN), 1 blocos faltando/vazios, 2 arquivo nao encontrado.
/// </summary>
public sealed class HandoffQualityTool(IProjectPaths paths) : ITool
{
  public string Name => "handoff_quality";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var handoff = args.Get("handoff");
    if (string.IsNullOrWhiteSpace(handoff))
    {
      Console.WriteLine("[ERRO] --handoff obrigatorio.");
      return ToolExit.Usage;
    }

    var path = ValidatorSupport.Resolve(paths, handoff);
    var content = ValidatorSupport.ReadOrNull(path);
    if (content is null && !Path.IsPathRooted(handoff))
    {
      path = Path.GetFullPath(handoff);
      content = ValidatorSupport.ReadOrNull(path);
    }
    if (content is null)
    {
      Console.WriteLine($"[ERRO] handoff nao encontrado: {handoff}");
      return ToolExit.Usage;
    }

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Handoff Quality - {Path.GetFileName(path)}");
    Console.WriteLine($"  Path: {path}");
    Console.WriteLine(bar);
    Console.WriteLine();

    var result = HandoffQualityRule.Evaluate(content);
    foreach (var line in result.Lines)
      Console.WriteLine(line);

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    if (result.Failed)
    {
      Console.WriteLine("Resultado: FALHA. Handoff incompleto. Rever blocos faltantes / vazios "
        + "antes de invocar o proximo agente.");
      return ToolExit.Fail;
    }
    Console.WriteLine(result.Warned
      ? "Resultado: SUCESSO COM ALERTAS."
      : "Resultado: SUCESSO. Handoff cumpre o contrato.");
    return ToolExit.Ok;
  }
}
