using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Activities;
using PeopleBudget.Orchestrator.Application.Interfaces.Realtime;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions.Gates;

public class DecideExecutionGateCommandHandler
  : IRequestHandler<DecideExecutionGateCommand, ExecutionGateDto>
{
  private readonly IExecutionGateRepository _gates;
  private readonly IWorkflowExecutionRepository _executions;
  private readonly IActivityExecutionSync _activitySync;
  private readonly IGateNotifier _notifier;
  private readonly IWorkflowRepository? _workflows;
  private readonly Interfaces.Execution.IExecutionChecklistService? _checklist;

  public DecideExecutionGateCommandHandler(
    IExecutionGateRepository gates,
    IWorkflowExecutionRepository executions,
    IActivityExecutionSync activitySync,
    IGateNotifier notifier,
    IWorkflowRepository? workflows = null,
    Interfaces.Execution.IExecutionChecklistService? checklist = null)
  {
    _gates = gates;
    _executions = executions;
    _activitySync = activitySync;
    _notifier = notifier;
    _workflows = workflows;
    _checklist = checklist;
  }

  private static readonly HashSet<string> AllowedVerdicts =
    new(StringComparer.OrdinalIgnoreCase) { "approved", "adjust", "rejected" };

  public async Task<ExecutionGateDto> Handle(DecideExecutionGateCommand cmd, CancellationToken ct)
  {
    var verdict = (cmd.Verdict ?? string.Empty).Trim();
    if (!AllowedVerdicts.Contains(verdict))
      throw new DomainException(
        $"Veredito '{cmd.Verdict}' invalido. Use 'approved', 'adjust' ou 'rejected'.");

    if (string.Equals(verdict, "adjust", StringComparison.OrdinalIgnoreCase)
        && string.IsNullOrWhiteSpace(cmd.Comment))
      throw new DomainException("O veredito 'adjust' exige um comentario explicando o ajuste.");

    var gate = await _gates.GetByIdAsync(cmd.GateId, ct)
      ?? throw new DomainException($"Gate '{cmd.GateId}' nao encontrado.");
    if (gate.Status != EGateStatus.Pending)
      throw new DomainException("Esta aprovacao ja foi decidida. Atualize a tela; nenhuma nova tentativa foi criada.");

    var execution = await _executions.GetByIdAsync(gate.ExecutionId, ct);
    if (execution?.HumanHandoffsRequired == true && gate.StepOrder is int selectedOrder)
      execution.SelectHumanHandoff(selectedOrder);
    if (execution is { Status: EExecutionStatus.AwaitingApproval, PendingHumanHandoff: null }
      && gate.StepOrder is { } order && _workflows is not null
      && await _workflows.GetByIdAsync(execution.WorkflowId, ct) is { } workflow)
      execution.RestoreLegacyHumanHandoff(workflow, order);
    if (execution?.HumanHandoffsRequired == true)
    {
      if (!string.Equals(verdict, "rejected", StringComparison.OrdinalIgnoreCase)
        && execution.StepRuns.Any(r => r.EndedAt is null))
        throw new DomainException("Os ramos ainda estao em execucao. Aguarde o encerramento das tentativas antes de aprovar ou ajustar o handoff.");
      if (cmd.DecidedBy == Guid.Empty)
        throw new DomainException("A decisao exige o usuario humano autenticado.");
      if (execution.Status != EExecutionStatus.AwaitingApproval || execution.PendingHumanHandoff?.StepOrder != gate.StepOrder)
        throw new DomainException("O handoff mudou. Atualize a tela antes de decidir.");
    }
    if (execution is not null && string.Equals(verdict, "approved", StringComparison.OrdinalIgnoreCase))
      await Services.AcceptanceScopeDecision.ApplyAsync(execution, gate, _checklist, cmd.DecidedBy, cmd.ApprovedCriterionIds, ct);
    gate.Decide(verdict, cmd.Comment, cmd.DecidedBy);
    if (execution != null)
    {
      if (ApplyToExecution(execution, gate))
        await _executions.UpdateAsync(execution, ct);

      await SyncActivityAsync(execution, ct);
    }
    await _gates.UpdateAsync(gate, ct);

    var dto = gate.ToDto();
    await _notifier.GateDecidedAsync(dto, ct);
    return dto;
  }

  /// <summary>
  /// Traduz o veredito para o aggregate e diz se houve mudanca a persistir (RIC-209).
  ///
  /// Antes, so 'rejected' tocava a execucao: 'approved' e 'adjust' eram no-op porque
  /// quem reagia era o harness da CLI em polling. Com o MAF criando gate ao pausar,
  /// o mesmo endpoint precisa RETOMAR a execucao conduzida pelo backend — senao os
  /// botoes da tela decidem o gate e a execucao fica parada para sempre.
  ///
  /// Aprovar e ajustar so agem quando a execucao esta AGUARDANDO APROVACAO: no
  /// modelo conduzido por CLI a execucao segue Running enquanto o hook aguarda, e
  /// mexer nela ali quebraria aquele fluxo. Rejeitar continua valendo para os dois,
  /// como antes.
  /// </summary>
  private static bool ApplyToExecution(WorkflowExecution execution, ExecutionGate gate)
  {
    if (string.Equals(gate.Verdict, "rejected", StringComparison.OrdinalIgnoreCase))
    {
      execution.Reject(gate.Comment ?? $"Gate '{gate.GateName}' rejeitado pelo operador.");
      return true;
    }

    if (execution.Status != EExecutionStatus.AwaitingApproval) return false;

    if (string.Equals(gate.Verdict, "approved", StringComparison.OrdinalIgnoreCase))
    {
      execution.Approve(gate.Comment, gate.DecidedBy);
      execution.RequeueForWorker(Environment.MachineName);
      return true;
    }

    if (string.Equals(gate.Verdict, "adjust", StringComparison.OrdinalIgnoreCase))
    {
      execution.RequestAdjustment(gate.Comment!);
      execution.RequeueForWorker(Environment.MachineName);
      return true;
    }

    return false;
  }

  /// <summary>Reflete status/timestamps da execucao na denormalizacao
  /// `Activity.LastExecution*`. No-op quando a execucao nao tem ActivityId.</summary>
  private Task SyncActivityAsync(WorkflowExecution execution, CancellationToken ct) =>
    _activitySync.SyncAsync(execution, ct);
}
