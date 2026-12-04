using System.Collections;
using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Tools do checklist obrigatorio da execucao (linha do tempo da atividade). O agente le no inicio,
/// registra tarefas junto aos criterios de aceite e marca cada item com evidencia ao
/// concluir. A conclusao da atividade recusa enquanto houver item pendente.
/// </summary>
public sealed class ChecklistMcpToolSet(IExecutionChecklistService checklist) : INativeMcpToolSet
{
  /// <summary>Le o checklist.</summary>
  public const string Get = "checklist_get";
  /// <summary>Registra os passos do agente.</summary>
  public const string SetSteps = "checklist_set_steps";
  /// <summary>Marca um item.</summary>
  public const string Check = "checklist_check";

  private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new(Get, "Le o checklist obrigatorio da execucao (linha do tempo da atividade): branch da base certa, um item por criterio de aceite da ISSUE (ou os passos do agente quando a ISSUE nao tem criterios), PR com o template e resumo na ISSUE com o link do PR. Chamar no INICIO da atividade e antes de concluir. A atividade so conclui com todos os itens marcados.",
      """{"type":"object","properties":{"executionId":{"type":"string"}},"required":["executionId"]}"""),
    new(SetSteps, "Backend e frontend registram SOMENTE seu plano. Informe stepOrder e stepRunId da propria etapa e criteria: [{criterionId: ac-N, tasks: [tarefa verificavel]}]. Selecione apenas CAs com trabalho no repositorio do agente; um CA compartilhado exige tarefas independentes nos dois planos. Nao altere o plano de outro agente. criteria vazio exige noImpactReason. Consulte stages[].developmentItems, planPath e acceptanceScope em checklist_get. steps sem recorte e apenas compatibilidade legada.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"stepOrder":{"type":"integer"},"stepRunId":{"type":"string"},"criteria":{"type":"array","items":{"type":"object","properties":{"criterionId":{"type":"string"},"tasks":{"type":"array","items":{"type":"string"},"minItems":1}},"required":["criterionId","tasks"]}},"noImpactReason":{"type":"string"},"steps":{"type":"array","items":{"type":"string"}}},"required":["executionId"]}"""),
    new(Check, "Registra resultado com evidencia verificavel: succeeded=true confirma sucesso; succeeded=false registra erro por item da etapa. Itens nao avaliados permanecem Pending. Cada implementador: apos acceptance-plan, pare a chamada e aguarde o gate humano do plan.md; stages[].acceptanceScope.approvedCriterionIds da propria etapa define quais CAs entram no diff. CAs excluidos continuam pendentes, sem retomada automatica. CAs pendentes no escopo aprovado impedem avaliar os itens 3 a 6, inclusive com succeeded=false. Para checklist POR ETAPA informe stepOrder e stepRunId devolvidos por checklist_get; itemId deve pertencer ao agente dessa etapa. Para planos por agente, ac-N e task-N tambem exigem stepOrder e stepRunId; confira stages[].developmentItems e stages[].acceptanceScope. Somente checklists legados usam marcacao global sem etapa. notApplicable so vale para mongo-review com sucesso e justificativa. task-finalized e exclusivo do sistema.",
      """{"type":"object","properties":{"executionId":{"type":"string"},"itemId":{"type":"string"},"stepOrder":{"type":"integer"},"stepRunId":{"type":"string"},"succeeded":{"type":"boolean","default":true},"notApplicable":{"type":"boolean"},"evidence":{"type":"string","description":"Evidencia curta (ate 500 caracteres)"}},"required":["executionId","itemId","evidence"]}"""),
  ];

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName) => Catalog.Any(t => t.Name == toolName);

  public async Task<string> InvokeAsync(string toolName, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
  {
    var executionId = Guid.TryParse(NativeMcpArguments.Required(arguments, "executionId"), out var id)
      ? id
      : throw new ArgumentException("executionId invalido.");

    object? result = toolName switch
    {
      Get => (object?)await checklist.EnsureAsync(executionId, ct)
        ?? new { status = "not-applicable", message = "Execucao sem checklist: nao existe, nao tem ISSUE ou ja terminou." },
      SetSteps => await SetPlanAsync(executionId, arguments, ct),
      Check => await CheckAsync(executionId, arguments, ct),
      _ => throw new ArgumentException("Tool de checklist desconhecida."),
    };
    return JsonSerializer.Serialize(result, Json);
  }

  private Task<PeopleBudget.Orchestrator.Application.DTOs.ExecutionChecklistDto> SetPlanAsync(
    Guid executionId, IReadOnlyDictionary<string, object> arguments, CancellationToken ct)
  {
    if (!arguments.TryGetValue("criteria", out var raw)) return checklist.SetStepsAsync(executionId, Steps(arguments), ct);
    if (!int.TryParse(NativeMcpArguments.Required(arguments, "stepOrder"), out var order)
      || !Guid.TryParse(NativeMcpArguments.Required(arguments, "stepRunId"), out var runId))
      throw new ArgumentException("Informe stepOrder e stepRunId da propria tentativa.");
    var criteria = JsonSerializer.Deserialize<List<PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.AgentPlanCriterionInput>>(
      JsonSerializer.Serialize(raw), Json) ?? throw new ArgumentException("criteria deve ser um array.");
    if (criteria.Any(c => c.Tasks is null)) throw new ArgumentException("Cada criterio precisa de tasks.");
    var reason = arguments.TryGetValue("noImpactReason", out var value) ? value?.ToString() : null;
    return checklist.SetAgentPlanAsync(executionId, order, runId, criteria, reason, ct);
  }

  private Task<PeopleBudget.Orchestrator.Application.DTOs.ExecutionChecklistDto> CheckAsync(
    Guid executionId, IReadOnlyDictionary<string, object> arguments, CancellationToken ct)
  {
    var itemId = NativeMcpArguments.Required(arguments, "itemId");
    var evidence = NativeMcpArguments.Required(arguments, "evidence");
    var succeeded = true;
    if (arguments.TryGetValue("succeeded", out var outcome) && !bool.TryParse(outcome?.ToString(), out succeeded))
      throw new ArgumentException("succeeded deve ser true ou false.");
    if (!arguments.ContainsKey("stepOrder") && !arguments.ContainsKey("stepRunId"))
    {
      if (!succeeded) throw new ArgumentException("O resultado de erro exige stepOrder e stepRunId da etapa.");
      return checklist.CheckAsync(executionId, itemId, evidence, "agent", ct);
    }
    if (!int.TryParse(NativeMcpArguments.Required(arguments, "stepOrder"), out var order)
      || !Guid.TryParse(NativeMcpArguments.Required(arguments, "stepRunId"), out var runId))
      throw new ArgumentException("stepOrder e stepRunId da tentativa atual sao obrigatorios para marcar a etapa.");
    var notApplicable = arguments.TryGetValue("notApplicable", out var value) && bool.TryParse(value?.ToString(), out var flag) && flag;
    return checklist.CheckStageAsync(executionId, order, runId, itemId, evidence, notApplicable, ct, succeeded);
  }

  /// <summary>Passos do argumento: array JSON, texto com array JSON ou uma linha por passo.</summary>
  public static IReadOnlyList<string> Steps(IReadOnlyDictionary<string, object> arguments)
  {
    if (!arguments.TryGetValue("steps", out var raw) || raw is null)
      throw new ArgumentException("Parametro obrigatorio ausente: 'steps'.");

    switch (raw)
    {
      case JsonElement { ValueKind: JsonValueKind.Array } array:
        return array.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() ?? string.Empty : e.GetRawText()).ToList();
      case JsonElement { ValueKind: JsonValueKind.String } text:
        return FromText(text.GetString());
      case string text:
        return FromText(text);
      case IEnumerable items:
        return items.Cast<object?>().Select(item => item?.ToString() ?? string.Empty).ToList();
      default:
        return FromText(raw.ToString());
    }
  }

  private static IReadOnlyList<string> FromText(string? text)
  {
    var value = (text ?? string.Empty).Trim();
    if (value.StartsWith('[') && JsonArray(value) is { } list) return list;
    return value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(line => line.TrimStart('-', '*', ' ')).ToList();
  }

  private static List<string>? JsonArray(string value)
  {
    try
    {
      return JsonSerializer.Deserialize<List<string>>(value);
    }
    catch (JsonException)
    {
      return null;
    }
  }
}
