using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Tools;

namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Valida que um agente cumpriu seu Step antes do handoff (porta do
/// <c>step_completion.py</c>). Os outputs esperados vem do catalogo de agentes da API
/// (Agent.outputs[] filtrados pela variante do workflow), fonte UNICA desde a RIC-101 — o
/// <c>agent_outputs</c> saiu do config.json. Exit: 0 sucesso (pode ter WARN), 1 algum artefato
/// reprovou ou outputs indisponiveis, 2 uso invalido ou output-dir inexistente.
/// </summary>
public sealed class StepCompletionTool(IProjectPaths paths, IOrchestratorApi api) : ITool
{
  public string Name => "step_completion";

  public int Run(IReadOnlyList<string> argv)
  {
    var args = new ArgList(argv);
    var agentId = args.Get("agent-id");
    var issue = args.Get("issue");
    var outputDir = args.Get("output-dir");
    if (string.IsNullOrWhiteSpace(agentId)
      || string.IsNullOrWhiteSpace(issue)
      || string.IsNullOrWhiteSpace(outputDir))
    {
      Console.Error.WriteLine("[ERRO] --agent-id, --issue e --output-dir sao obrigatorios.");
      return ToolExit.Usage;
    }

    var workflow = args.GetOr("workflow", string.Empty);
    var dir = ValidatorSupport.Resolve(paths, outputDir);

    if (!Directory.Exists(dir))
    {
      Console.WriteLine($"[ERRO] output-dir nao existe: {dir}");
      return ToolExit.Usage;
    }

    var (artifacts, source) = ResolveArtifacts(agentId, workflow, out var loadError);
    if (artifacts is null)
    {
      Console.Error.WriteLine(loadError);
      return ToolExit.Fail;
    }

    var bar = new string('=', 70);
    Console.WriteLine(bar);
    Console.WriteLine($"  Step Completion - {agentId}");
    Console.WriteLine($"  ISSUE: {issue}  |  Workflow: {(string.IsNullOrEmpty(workflow) ? "(generico)" : workflow)}");
    Console.WriteLine($"  Output dir: {dir}");
    Console.WriteLine($"  Fonte dos outputs: {source}");
    Console.WriteLine(bar);
    Console.WriteLine();

    var findings = new List<StepCompletionRule.Finding>();
    foreach (var art in artifacts)
    {
      var filePath = Path.Combine(dir, art.Name);
      var content = ValidatorSupport.ReadOrNull(filePath);
      findings.Add(StepCompletionRule.CheckArtifact(art, filePath, content, issue));
    }

    if (workflow == "sdd-simple" && File.Exists(Path.Combine(dir, "tecnico.md")))
    {
      var technical = ValidatorSupport.ReadOrNull(Path.Combine(dir, "tecnico.md"));
      var check = SddCompletenessRule.CheckDoc("tecnico.md", technical, issue, SddCompletenessRule.TechnicalDocs[0].Sections);
      findings.Add(new StepCompletionRule.Finding(check.Doc, check.Status, check.Messages));
    }
    else if (workflow == "sdd-simple")
    {
      var tasks = ValidatorSupport.ReadOrNull(Path.Combine(dir, "tasks.md"));
      var progress = ValidatorSupport.ReadOrNull(Path.Combine(dir, "progress.md"));
      var sync = StepCompletionRule.CheckSddSync(tasks, progress, agentId);
      if (sync is not null)
        findings.Add(sync);
    }

    var anyFail = false;
    var anyWarn = false;
    foreach (var f in findings)
    {
      Console.WriteLine($"  [{Label(f.Status)}] {f.Name,-40}");
      foreach (var msg in f.Messages)
        Console.WriteLine($"         {msg}");
      if (f.Status == "fail") anyFail = true;
      else if (f.Status == "warn") anyWarn = true;
    }

    Console.WriteLine();
    Console.WriteLine(new string('-', 70));
    if (anyFail)
    {
      Console.WriteLine("Resultado: FALHA. Agente nao cumpriu o Step completamente. "
        + "NAO prosseguir para handoff antes de corrigir.");
      return ToolExit.Fail;
    }
    Console.WriteLine(anyWarn
      ? "Resultado: SUCESSO COM ALERTAS. Step completo, mas verificar warnings."
      : "Resultado: SUCESSO. Step completo, pode passar o bastao.");
    return ToolExit.Ok;
  }

  /// <summary>Rotulo de 4 colunas do status, dentro dos colchetes, como no .py.</summary>
  private static string Label(string status) => status switch
  {
    "ok" => "OK  ",
    "warn" => "WARN",
    "fail" => "FAIL",
    "skip" => "SKIP",
    _ => "????",
  };

  /// <summary>
  /// Resolve os artifacts esperados do agente a partir do catalogo de agentes da API
  /// (Agent.outputs[], filtrados pela variante do workflow). Desde a RIC-101 a API e a FONTE
  /// UNICA: o <c>agent_outputs</c> saiu do config.json. Sem API disponivel, o step nao valida —
  /// e uma dependencia dura, com erro acionavel, em vez de cair num arquivo que ja nao existe.
  /// </summary>
  private (List<StepCompletionRule.ArtifactSpec>? Artifacts, string Source) ResolveArtifacts(
    string agentId, string workflow, out string error)
  {
    error = string.Empty;

    var variant = string.IsNullOrWhiteSpace(workflow) ? null : workflow.Replace('-', '_');
    var fromApi = api.GetAgentOutputs(agentId, variant);
    if (fromApi is { Count: > 0 })
      return (fromApi.Select(o => new StepCompletionRule.ArtifactSpec(o.Name, o.Type, o.Required)).ToList(),
        "API (catalogo de agentes)");

    error = DescribeOutputsFailure(agentId, api.LastAgentOutputsFailure);
    return (null, string.Empty);
  }

  /// <summary>
  /// Diz a causa REAL de nao ter conseguido o contrato de saida, com a acao que resolve
  /// aquela causa (RIC-227).
  ///
  /// Antes as tres situacoes — API fora, permissao negada e agente sem outputs — produziam a
  /// mesma frase, que mandava reiniciar a API e refazer login. Na execucao de 02/08 a causa
  /// era 403 no <c>/api/agents</c>: a validacao ficou desligada e o operador foi mandado
  /// consertar o que nao estava quebrado.
  /// </summary>
  private static string DescribeOutputsFailure(string agentId, AgentOutputsFailure failure)
  {
    var prefix = $"[ERRO] outputs do agente '{agentId}' indisponiveis";

    return failure switch
    {
      AgentOutputsFailure.Forbidden =>
        $"{prefix}: a API respondeu 403 em GET /api/agents. A sessao esta valida — o que falta e "
        + "PERMISSAO do seu perfil para o catalogo de agentes. Reiniciar a API ou refazer login "
        + "nao resolve: peca liberacao de acesso ao catalogo de agentes.",

      AgentOutputsFailure.Unauthorized =>
        $"{prefix}: a API respondeu 401 em GET /api/agents. A sessao expirou — entre de novo no "
        + "Portal e repita ('ma-hooks auth_status' mostra ate quando a sessao vale).",

      AgentOutputsFailure.NoSession =>
        $"{prefix}: nao ha sessao carregada para chamar a API. Entre no Portal e repita "
        + "('ma-hooks auth_status' diagnostica qual sessao esta em uso).",

      AgentOutputsFailure.NoOutputsDeclared =>
        $"{prefix}: a API respondeu, mas o agente nao existe no catalogo ou nao declara outputs "
        + "para esta variante de workflow. Cadastre os outputs do agente no Portal. Desde a "
        + "RIC-101 o contrato de saida vive no catalogo de agentes, nao mais em config.json.",

      _ =>
        $"{prefix}: a API do orquestrador nao respondeu. Garanta a API no ar e repita "
        + "(porta 6678, ASPNETCORE_ENVIRONMENT=Development).",
    };
  }
}
