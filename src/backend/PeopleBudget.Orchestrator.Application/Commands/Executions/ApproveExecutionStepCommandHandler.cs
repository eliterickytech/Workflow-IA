using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

/// <summary>
/// Decide o gate de aprovacao. Aprovar NAO executa nada: devolve a execucao para a fila e o
/// worker a retoma do ultimo step concluido (RIC-119).
///
/// Antes, aprovar chamava o executor e o restante do workflow rodava DENTRO do request HTTP —
/// metade do fluxo teria saido do request e a outra metade teria ficado. Alem disso, a execucao
/// voltava a Running carregando dono e heartbeat velhos, ficando elegivel para readocao: o worker
/// poderia encerra-la como interrompida enquanto a API ainda a executava.
/// </summary>
public class ApproveExecutionStepCommandHandler
  : IRequestHandler<ApproveExecutionStepCommand, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _executionRepo;
  private readonly IExecutionGateRepository _gates;
  private readonly IActivityExecutionSync _activitySync;
  private readonly ILogger<ApproveExecutionStepCommandHandler> _logger;
  private readonly Interfaces.ICurrentUserService? _currentUser;
  private readonly IWorkflowRepository? _workflows;
  private readonly Interfaces.Execution.IExecutionChecklistService? _checklist;

  public ApproveExecutionStepCommandHandler(
    IWorkflowExecutionRepository executionRepo,
    IExecutionGateRepository gates,
    IActivityExecutionSync activitySync,
    ILogger<ApproveExecutionStepCommandHandler> logger,
    Interfaces.ICurrentUserService? currentUser = null,
    IWorkflowRepository? workflows = null, Interfaces.Execution.IExecutionChecklistService? checklist = null)
  {
    _executionRepo = executionRepo;
    _gates = gates;
    _activitySync = activitySync;
    _logger = logger;
    _currentUser = currentUser;
    _workflows = workflows;
    _checklist = checklist;
  }

  public async Task<ExecutionDto> Handle(
    ApproveExecutionStepCommand command, CancellationToken ct)
  {
    var executionId = Guid.Parse(command.ExecutionId);
    var execution = await _executionRepo.GetByIdAsync(executionId, ct)
      ?? throw new DomainException($"Execution '{command.ExecutionId}' not found.");

    if (command.Approved && execution.HumanHandoffsRequired && execution.StepRuns.Any(r => r.EndedAt is null))
      throw new DomainException("Os ramos ainda estao em execucao. Aguarde o encerramento das tentativas antes de aprovar o handoff.");

    if (execution.HumanHandoffsRequired && command.StepOrder is int selectedOrder)
    {
      if (!execution.SelectHumanHandoff(selectedOrder)) EnsureDecisionIsNotStale(execution, command.StepOrder);
    }
    else EnsureDecisionIsNotStale(execution, command.StepOrder);

    var pendingOrder = command.StepOrder ?? execution.PendingHumanHandoff?.StepOrder
      ?? (execution.AwaitingStepOrders.Count == 1 ? execution.AwaitingStepOrders[0] : (int?)null);
    if (execution is { Status: EExecutionStatus.AwaitingApproval, PendingHumanHandoff: null }
      && pendingOrder is { } order && _workflows is not null
      && await _workflows.GetByIdAsync(execution.WorkflowId, ct) is { } workflow)
      execution.RestoreLegacyHumanHandoff(workflow, order);

    if (command.Approved)
    {
      if (execution.PendingHumanHandoff is { } handoff && StageChecklistPolicy.IsImplementer(handoff.AgentName) && _checklist is not null)
      {
        var gate = (await _gates.ListByExecutionAsync(execution.Id, ct))
          .LastOrDefault(g => g.Status == EGateStatus.Pending && g.StepOrder == handoff.StepOrder);
        if (gate is null || _currentUser?.IsAuthenticated != true || _currentUser.UserId is not Guid actor)
          throw new DomainException("Aprovacao do plano exige gate e usuario humano autenticado.");
        await Services.AcceptanceScopeDecision.ApplyAsync(execution, gate, _checklist, actor, null, ct);
        await _gates.UpdateAsync(gate, ct);
      }
      else if (execution.PendingHumanHandoff?.CheckpointKind == "acceptance-plan")
        throw new DomainException("Servico de aprovacao do plano indisponivel.");
      execution.Approve(command.Feedback, _currentUser?.IsAuthenticated == true ? _currentUser.UserId : null);
      execution.RequeueForWorker(Environment.MachineName);
    }
    else
    {
      execution.Reject(command.Feedback ?? "Rejected without feedback.");
    }

    await _executionRepo.UpdateAsync(execution, ct);
    await CloseOpenGatesAsync(execution.Id, command.Approved, command.Feedback, pendingOrder, ct);
    await _activitySync.SyncAsync(execution, ct);
    return execution.ToDto();
  }

  /// <summary>
  /// Recusa a decisao quando o step que o operador estava vendo nao e mais o step
  /// corrente da execucao (RIC-141).
  ///
  /// A janela e real: a tela pinta o gate do step 3, o worker avanca, e o clique que
  /// chega depois seria aplicado ao step 4 — que o operador nunca viu. Como
  /// <c>Approve()</c> so transita o status, nada no caminho anterior notava a troca;
  /// o <c>stepOrder</c> vinha no corpo da requisicao desde sempre e era ignorado.
  ///
  /// Sem <paramref name="expectedStepOrder"/> nao ha o que conferir, e o comportamento
  /// e o antigo: decide sem verificar. Isso mantem funcionando quem ja chamava o
  /// endpoint sem o campo.
  /// </summary>
  private static void EnsureDecisionIsNotStale(WorkflowExecution execution, int? expectedStepOrder)
  {
    if (expectedStepOrder is not int expected) return;

    var current = CurrentStepOrder(execution);
    if (current is null || current == expected) return;

    throw new DomainException(
      $"A execucao ja avancou para o step {current} — sua tela ainda mostrava o step {expected}. "
      + "A decisao NAO foi aplicada. Atualize a tela e decida sobre o step atual.");
  }

  /// <summary>Step em andamento; na ausencia de um em aberto, o ultimo que rodou.
  /// Mesmo criterio do <c>RequestExecutionGateCommandHandler</c> — se os dois
  /// divergissem, o gate exibido e o gate verificado poderiam ser outros.</summary>
  private static int? CurrentStepOrder(WorkflowExecution execution)
    => execution.StepRuns
        .OrderBy(run => run.StartedAt)
        .LastOrDefault(run => run.EndedAt == null)?.StepOrder
      ?? execution.StepRuns
        .OrderBy(run => run.StartedAt)
        .LastOrDefault()?.StepOrder;

  /// <summary>
  /// Fecha os gates que ainda estavam pendentes desta execucao (RIC-209). Desde que o
  /// MAF passou a registrar um <c>ExecutionGate</c> ao pausar, decidir por este
  /// endpoint sem fechar o gate deixaria a tela mostrando uma aprovacao pendente de
  /// uma execucao que ja voltou a rodar. Falha aqui nao derruba a decisao: a execucao
  /// ja foi atualizada, e um gate orfao e ruido, nao perda.
  ///
  /// <c>DecidedBy</c> vai como <see cref="Guid.Empty"/> de proposito: este comando nao
  /// carrega o usuario, e a decisao real foi registrada na execucao — aqui o gate so
  /// esta sendo conciliado. Decisao tomada PELO gate (endpoint <c>decide</c>) grava o
  /// usuario de verdade.
  /// </summary>
  private async Task CloseOpenGatesAsync(
    Guid executionId, bool approved, string? feedback, int? stepOrder, CancellationToken ct)
  {
    try
    {
      var gates = await _gates.ListByExecutionAsync(executionId, ct);
      foreach (var gate in gates.Where(g => g.Status == EGateStatus.Pending && (!approved || stepOrder is null || g.StepOrder == stepOrder)))
      {
        gate.Decide(approved ? "approved" : "rejected", feedback, _currentUser?.UserId ?? Guid.Empty);
        await _gates.UpdateAsync(gate, ct);
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "Execucao {ExecutionId}: decisao aplicada, mas houve falha ao fechar os gates pendentes.",
        executionId);
    }
  }
}

