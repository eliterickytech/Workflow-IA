using System.Text.Json;
using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

/// <summary>
/// Tools de tracking de workflow expostas como conjunto proprio (RIC-228).
///
/// Diferente da versao que vivia so no provider do agente, este conjunto e
/// CONTEXT-FREE: nao depende de uma execucao em andamento, porque o gateway MCP
/// nao tem nenhuma. O que antes vinha por heranca do contexto de execucao agora
/// chega por parametro — quem tem contexto (o provider do agente) preenche os
/// valores antes de invocar, e quem nao tem (o gateway) recebe nulo em vez de
/// travar. Assim a mesma tool serve os dois consumidores.
/// </summary>
public sealed class WorkflowTrackingMcpToolSet : INativeMcpToolSet
{
  private const string StartTracking = "workflow_api_start_tracking";
  private const string RecordStep = "workflow_api_record_step";
  private const string ApproveStep = "workflow_api_approve_step";
  private const string CompleteExecution = "workflow_api_complete_execution";
  private const string FailExecution = "workflow_api_fail_execution";
  private const string CancelExecution = "workflow_api_cancel_execution";
  private const string GetExecution = "workflow_api_get_execution";
  private const string ListExecutions = "workflow_api_list_executions";

  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly IReadOnlyList<NativeMcpTool> Catalog =
  [
    new NativeMcpTool(
      StartTracking,
      "Inicia o tracking de uma execucao de workflow, com sprint, atividade, contexto, projetos e usuario opcionais.",
      """
      {"type":"object","properties":{"sprint":{"type":"string"},"activity":{"type":"string"},"context":{"type":"string"},"projects":{"type":"string","description":"Lista separada por virgula"},"userId":{"type":"string"},"executionId":{"type":"string"}},"required":["sprint","activity"]}
      """),
    new NativeMcpTool(
      RecordStep,
      "Registra a saida de um passo do workflow, com agente, ordem, tokens e custo.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"},"agentName":{"type":"string"},"stepOrder":{"type":"number","description":"Ordem do passo; aceita decimal (ex.: 1.11, 1.99)"},"output":{"type":"string"},"tokensUsed":{"type":"integer"},"costUsd":{"type":"number"},"agentId":{"type":"string"}},"required":["executionId","agentName","stepOrder","output"]}
      """),
    new NativeMcpTool(
      ApproveStep,
      "Aprova ou reprova um passo do workflow, com feedback opcional.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"},"stepOrder":{"type":"number","description":"Ordem do passo; aceita decimal (ex.: 1.11, 1.99)"},"approved":{"type":"boolean"},"feedback":{"type":"string"}},"required":["executionId","stepOrder","approved"]}
      """),
    new NativeMcpTool(
      CompleteExecution,
      "Conclui a execucao no Portal (o mesmo comando do botao): sincroniza a atividade, registra auditoria e notifica o dono.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"},"finalVerdict":{"type":"string","description":"Parecer final opcional"}},"required":["executionId"]}
      """),
    new NativeMcpTool(
      FailExecution,
      "Encerra a execucao como falha no Portal, com o motivo, sincronizando a atividade.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"},"reason":{"type":"string"}},"required":["executionId","reason"]}
      """),
    new NativeMcpTool(
      CancelExecution,
      "Cancela a execucao no Portal (o mesmo do botao Cancelar): sai de Atividades em andamento com o motivo registrado; o historico e mantido.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"},"reason":{"type":"string","description":"Motivo exibido na tela e no historico"}},"required":["executionId","reason"]}
      """),
    new NativeMcpTool(
      GetExecution,
      "Busca uma execucao pelo id.",
      """
      {"type":"object","properties":{"executionId":{"type":"string"}},"required":["executionId"]}
      """),
    new NativeMcpTool(
      ListExecutions,
      "Lista execucoes filtrando por sprint, atividade, projeto, agente, status, workflow e periodo.",
      """
      {"type":"object","properties":{"sprint":{"type":"string"},"activity":{"type":"string"},"project":{"type":"string"},"agentName":{"type":"string"},"status":{"type":"string"},"workflowId":{"type":"string"},"fromIso":{"type":"string"},"toIso":{"type":"string"}}}
      """),
  ];

  private readonly IMediator _mediator;
  private readonly Application.Interfaces.ICurrentUserService? _currentUser;
  private readonly Domain.Interfaces.Repositories.IWorkflowExecutionRepository? _executions;

  public WorkflowTrackingMcpToolSet(IMediator mediator, Application.Interfaces.ICurrentUserService? currentUser = null,
    Domain.Interfaces.Repositories.IWorkflowExecutionRepository? executions = null)
  {
    _mediator = mediator;
    _currentUser = currentUser;
    _executions = executions;
  }

  public IReadOnlyList<NativeMcpTool> Tools => Catalog;

  public bool Handles(string toolName)
    => Catalog.Any(tool => string.Equals(tool.Name, toolName, StringComparison.OrdinalIgnoreCase));

  public async Task<string> InvokeAsync(
    string toolName,
    IReadOnlyDictionary<string, object> arguments,
    CancellationToken ct = default)
  {
    if (toolName is ApproveStep or CompleteExecution or FailExecution or CancelExecution)
    {
      var execution = _executions is null ? null : await _executions.GetByIdAsync(ExecutionIdOf(arguments), ct);
      if (execution?.HumanHandoffsRequired == true)
        throw new Domain.Exceptions.DomainException("Somente o usuario humano no Portal pode decidir o handoff ou encerrar esta execucao. Registre o parecer e as pendencias.");
    }
    switch (toolName)
    {
      case StartTracking:
        return Serialize(new
        {
          ExecutionId = NativeMcpArguments.Optional(arguments, "executionId"),
          Sprint = NativeMcpArguments.Required(arguments, "sprint"),
          Activity = NativeMcpArguments.Required(arguments, "activity"),
          Context = NativeMcpArguments.Optional(arguments, "context"),
          Projects = ParseProjects(NativeMcpArguments.Optional(arguments, "projects")),
          UserId = NativeMcpArguments.Optional(arguments, "userId"),
          Status = "TrackedInCurrentExecution"
        });

      case RecordStep:
        return Serialize(await RecordStepAsync(arguments, ct));

      case ApproveStep:
      {
        var approved = await _mediator.Send(
          new ApproveExecutionStepCommand(
            NativeMcpArguments.Required(arguments, "executionId"),
            NativeMcpArguments.OptionalInt(arguments, "stepOrder", 0),
            NativeMcpArguments.OptionalBool(arguments, "approved", false),
            NativeMcpArguments.Optional(arguments, "feedback")),
          ct);

        return Serialize(approved);
      }

      case CompleteExecution:
        return Serialize(await _mediator.Send(new CompleteExecutionCommand(
          ExecutionIdOf(arguments), FinalVerdict: NativeMcpArguments.Optional(arguments, "finalVerdict"),
          ActorUserId: _currentUser?.UserId?.ToString(), ActorEmail: _currentUser?.Email), ct));

      case FailExecution:
        return Serialize(await _mediator.Send(new FailExecutionCommand(
          ExecutionIdOf(arguments), NativeMcpArguments.Required(arguments, "reason"),
          ActorUserId: _currentUser?.UserId?.ToString(), ActorEmail: _currentUser?.Email), ct));

      case CancelExecution:
        return Serialize(await _mediator.Send(new CancelExecutionCommand(
          ExecutionIdOf(arguments), NativeMcpArguments.Required(arguments, "reason"),
          _currentUser?.UserId?.ToString(), _currentUser?.Email), ct));

      case GetExecution:
      {
        var execution = await _mediator.Send(
          new GetExecutionQuery(NativeMcpArguments.Required(arguments, "executionId")),
          ct);

        return Serialize(execution);
      }

      case ListExecutions:
        return Serialize(new
        {
          From = ParseDate(NativeMcpArguments.Optional(arguments, "fromIso")),
          To = ParseDate(NativeMcpArguments.Optional(arguments, "toIso")),
          WorkflowId = ParseGuid(NativeMcpArguments.Optional(arguments, "workflowId")),
          Status = ParseStatus(NativeMcpArguments.Optional(arguments, "status")),
          Project = NativeMcpArguments.Optional(arguments, "project"),
          Sprint = NativeMcpArguments.Optional(arguments, "sprint"),
          Activity = NativeMcpArguments.Optional(arguments, "activity"),
          AgentName = NativeMcpArguments.Optional(arguments, "agentName"),
          Message = "List execution search is not exposed as an application query in this recovery slice."
        });

      default:
        throw new ArgumentException($"Tool '{toolName}' nao pertence ao conjunto de tracking de workflow.");
    }
  }

  /// <summary>
  /// Grava a etapa na execucao conduzida pela CLI quando ha tokens ou saida validos. Execucao
  /// do worker recusa (o MAF grava as proprias etapas) e a tool devolve so o rastro, como antes.
  /// </summary>
  /// <param name="arguments">Argumentos da tool.</param>
  /// <param name="ct">Cancelamento.</param>
  private async Task<object> RecordStepAsync(IReadOnlyDictionary<string, object> arguments, CancellationToken ct)
  {
    var executionId = NativeMcpArguments.Required(arguments, "executionId");
    var agentName = NativeMcpArguments.Required(arguments, "agentName");
    var stepOrder = NativeMcpArguments.OptionalInt(arguments, "stepOrder", 0);
    var tokensUsed = NativeMcpArguments.OptionalInt(arguments, "tokensUsed", 0);
    var costUsd = NativeMcpArguments.OptionalDecimal(arguments, "costUsd", 0);
    var output = NativeMcpArguments.Required(arguments, "output");

    var status = "RecordedInAgentTrace";
    var command = UpsertExternalStepRunCommand.FromRecordStep(
      executionId, agentName, stepOrder, tokensUsed, costUsd, output,
      _currentUser?.UserId?.ToString(), _currentUser?.Email);
    if (command is not null)
    {
      try
      {
        await _mediator.Send(command, ct);
        status = UpsertExternalStepRunCommand.RecordedStatus;
      }
      catch (ExternalStepRunRejectedException)
      {
      }
    }

    return new
    {
      ExecutionId = executionId,
      AgentName = agentName,
      AgentId = NativeMcpArguments.Optional(arguments, "agentId"),
      StepOrder = stepOrder,
      TokensUsed = tokensUsed,
      CostUsd = costUsd,
      Output = output,
      Status = status
    };
  }

  private static string Serialize(object? payload) => JsonSerializer.Serialize(payload, JsonOptions);

  private static List<string> ParseProjects(string? projects)
  {
    if (string.IsNullOrWhiteSpace(projects))
      return [];

    return projects
      .Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToList();
  }

  private static DateTime? ParseDate(string? value)
    => DateTime.TryParse(value, out var parsed) ? parsed : null;

  private static Guid? ParseGuid(string? value)
    => Guid.TryParse(value, out var parsed) ? parsed : null;

  private static EExecutionStatus? ParseStatus(string? value)
    => Enum.TryParse<EExecutionStatus>(value, true, out var parsed) ? parsed : null;

  /// <summary>Encerrar exige a execucao real: id invalido vira erro, nunca um "ok" sem efeito.</summary>
  private static Guid ExecutionIdOf(IReadOnlyDictionary<string, object> arguments)
    => Guid.TryParse(NativeMcpArguments.Required(arguments, "executionId"), out var id)
      ? id
      : throw new ArgumentException("executionId invalido: informe o id (GUID) da execucao.");
}
