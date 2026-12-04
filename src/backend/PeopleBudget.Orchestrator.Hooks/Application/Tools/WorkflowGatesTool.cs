using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Tangibiliza para o orquestrador/agentes o gate HITL configurado POR STEP no
/// workflow da base (WorkflowStep.requiresApproval, editavel no builder do
/// portal). Leitura FRESCA a cada invocacao — o usuario pode ligar/desligar o
/// flag com a execucao em andamento. Exit: 0 sucesso, 1 API indisponivel ou
/// workflow inexistente (o gate do template condition trata como fail-safe =
/// gate LIGADO), 2 uso invalido.
/// </summary>
public sealed class WorkflowGatesTool(IOrchestratorApi api) : ITool
{
  public string Name => "workflow_gates";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var workflow = args.Get("workflow");
    if (string.IsNullOrWhiteSpace(workflow))
    {
      Console.Error.WriteLine("[ERRO] --workflow e obrigatorio (ex.: --workflow basic).");
      return ToolExit.Usage;
    }

    var gates = api.GetWorkflowGates(workflow);
    if (gates is null)
    {
      Console.Error.WriteLine($"[ERRO] workflow '{workflow}' indisponivel: API do orquestrador fora ou workflow "
        + "inexistente. FAIL-SAFE: tratar todos os gates como LIGADOS. Rode 'ma-hooks auth_login' com a API de pe.");
      return ToolExit.Fail;
    }

    Console.WriteLine($"Gates HITL do workflow '{workflow}' (fonte: base de dados, leitura fresca):");
    foreach (var g in gates)
    {
      var flag = g.RequiresApproval ? "LIGADO" : "desligado";
      Console.WriteLine($"  step {g.Order} | {g.AgentName} | requiresApproval={g.RequiresApproval.ToString().ToLowerInvariant()} ({flag}) | {g.StepType}");
    }
    return ToolExit.Ok;
  }
}
