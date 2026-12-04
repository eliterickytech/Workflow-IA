using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Notifications;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.Application.Commands.Executions;

public class ExecutionNotFoundException : DomainException
{
  public ExecutionNotFoundException(string id) : base($"Execution '{id}' not found.") { }
}

/// <summary>
/// Resolve o ator (usuario autenticado) para os eventos de audit do ciclo de
/// vida do workflow. Quando o token nao traz claims (ex.: chamada de sistema),
/// usa uma identidade de servico para nao quebrar a validacao do AuditLog.
/// </summary>
internal static class WorkflowAuditActor
{
  public const string SystemUserId = "orchestrator";
  public const string SystemEmail = "orchestrator@system";

  public static (string ActorUserId, string ActorEmail) Resolve(string? actorUserId, string? actorEmail)
    => (string.IsNullOrWhiteSpace(actorUserId) ? SystemUserId : actorUserId!.Trim(),
        string.IsNullOrWhiteSpace(actorEmail) ? SystemEmail : actorEmail!.Trim());
}

public class TrackingLifecycleHandlers :
  IRequestHandler<CompleteExecutionCommand, ExecutionDto>,
  IRequestHandler<FailExecutionCommand, ExecutionDto>,
  IRequestHandler<CancelExecutionCommand, ExecutionDto>,
  IRequestHandler<RecordHookEventCommand, ExecutionDto>
{
  private readonly IWorkflowExecutionRepository _repository;
  private readonly IActivityRepository _activityRepository;
  private readonly IAuditLogService _auditLog;
  private readonly IHookEventRepository _hookEventRepository;
  private readonly INotificationService _notifications;
  private readonly ISender _sender;
  private readonly ILogger<TrackingLifecycleHandlers> _logger;
  private readonly Interfaces.Execution.IExecutionChecklistService? _checklist;

  public TrackingLifecycleHandlers(
    IWorkflowExecutionRepository repository,
    IActivityRepository activityRepository,
    IAuditLogService auditLog,
    IHookEventRepository hookEventRepository,
    INotificationService notifications,
    ISender sender,
    ILogger<TrackingLifecycleHandlers> logger,
    Interfaces.Execution.IExecutionChecklistService? checklist = null)
  {
    _checklist = checklist;
    _repository = repository;
    _activityRepository = activityRepository;
    _auditLog = auditLog;
    _hookEventRepository = hookEventRepository;
    _notifications = notifications;
    _sender = sender;
    _logger = logger;
  }

  /// <summary>
  /// Sincroniza a denormalizacao `Activity.LastExecution*` apos qualquer
  /// transicao de estado da execucao. Chamado depois de UpdateAsync da
  /// execucao para refletir status/timestamps na Activity (UI consome essa
  /// info no card "ultima execucao" do detalhe + filtros da listagem).
  /// </summary>
  private async Task SyncActivityFromExecutionAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    CancellationToken ct)
  {
    if (!execution.ActivityId.HasValue) return;

    var activity = await _activityRepository.GetByIdAsync(
      new Domain.ValueObjects.ActivityId(execution.ActivityId.Value), ct);
    if (activity == null) return;

    ActivityExecutionProjection.Apply(activity, execution);

    await _activityRepository.UpdateAsync(activity, ct);
  }

  /// <summary>
  /// Cria uma notificacao para o dono da atividade quando a execucao termina
  /// (RIC-96). Destinatario = <c>Activity.UserId</c> (dono) ou, na falta,
  /// <c>Activity.CreatedBy</c>. Best-effort: qualquer falha aqui e logada e
  /// engolida para nao quebrar o tracking do ciclo de vida da execucao.
  /// </summary>
  private async Task NotifyActivityOwnerAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    ENotificationCategory category,
    string title,
    string content,
    CancellationToken ct)
  {
    try
    {
      if (!execution.ActivityId.HasValue) return;

      var activity = await _activityRepository.GetByIdAsync(
        new Domain.ValueObjects.ActivityId(execution.ActivityId.Value), ct);
      if (activity == null) return;

      var recipient = activity.UserId ?? activity.CreatedBy;
      if (recipient == Guid.Empty) return;

      await _notifications.NotifyAsync(recipient, activity.ProjectId, title, content, category, ct);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex,
        "Falha ao criar notificacao de fim de atividade para a execucao {ExecutionId}.",
        execution.Id);
    }
  }

  /// <summary>
  /// Conclui a execucao. O checklist obrigatorio (branch, criterios ou passos, PR e comentario na
  /// ISSUE) precisa estar completo: item pendente recusa com a lista do que falta. So o
  /// <c>--force-close</c> do <c>ma-hooks track_activity end-activity</c> (motivo registrado no veredito)
  /// conclui com pendencia.
  /// </summary>
  public async Task<ExecutionDto> Handle(CompleteExecutionCommand cmd, CancellationToken ct)
  {
    var execution = await Load(cmd.ExecutionId, ct);
    if (_checklist is not null && !cmd.ForceClose && !execution.IsInTerminalState)
      await _checklist.EnsureCompleteAsync(cmd.ExecutionId, ct);
    execution.Complete(cmd.EndedAt ?? DateTime.UtcNow, cmd.FinalVerdict);
    await _repository.UpdateAsync(execution, ct);
    await SyncActivityFromExecutionAsync(execution, ct);
    await Audit(AuditAction.WorkflowActivityCompleted, cmd.ActorUserId, cmd.ActorEmail, execution, new()
    {
      ["finalVerdict"] = cmd.FinalVerdict ?? "",
    }, ct);
    await NotifyActivityOwnerAsync(
      execution,
      ENotificationCategory.Success,
      "Atividade concluida",
      "O agente finalizou a implementacao da atividade. Revise o resultado quando puder.",
      ct);
    await TrySyncActivityArtifactsAsync(execution, cmd.ActorUserId, ct);
    return execution.ToDto();
  }

  /// <summary>
  /// RIC-178: ao completar a execucao, dispara o run FileToDb no escopo da atividade
  /// para derivar o gate ArtifactsSynced (marcado so se o run fechar limpo). Best-effort:
  /// falha aqui e logada e engolida — nao quebra o tracking; o override manual continua
  /// disponivel via <c>ma gate --gate artifacts-synced</c>.
  /// </summary>
  private async Task TrySyncActivityArtifactsAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    string? actorUserId,
    CancellationToken ct)
  {
    try
    {
      if (!execution.ActivityId.HasValue) return;

      var activity = await _activityRepository.GetByIdAsync(
        new Domain.ValueObjects.ActivityId(execution.ActivityId.Value), ct);
      if (activity == null) return;

      var actor = Guid.TryParse(actorUserId, out var parsed) && parsed != Guid.Empty
        ? parsed
        : activity.UserId ?? activity.CreatedBy;

      var result = await _sender.Send(new CatalogSync.SyncActivityArtifactsCommand(
        activity.Code, actor,
        new Models.CatalogSync.CatalogSyncScope(actor, activity.ProjectId)), ct);

      if (!result.GateMarked)
        _logger.LogWarning(
          "ArtifactsSync pos-execucao [{Issue}]: gate nao marcado ({Reason}).",
          activity.Code, result.Reason);
    }
    catch (Exception ex)
    {
      _logger.LogWarning(ex, "ArtifactsSync pos-execucao falhou; gate segue manual para esta atividade.");
    }
  }

  public async Task<ExecutionDto> Handle(FailExecutionCommand cmd, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(cmd.Reason))
      throw new ArgumentException("Reason is required.", nameof(cmd.Reason));

    var execution = await Load(cmd.ExecutionId, ct);
    execution.Fail(cmd.EndedAt ?? DateTime.UtcNow, cmd.Reason, cmd.FinalVerdict);
    await _repository.UpdateAsync(execution, ct);
    await SyncActivityFromExecutionAsync(execution, ct);
    await Audit(AuditAction.WorkflowActivityFailed, cmd.ActorUserId, cmd.ActorEmail, execution, new()
    {
      ["reason"] = cmd.Reason,
      ["finalVerdict"] = cmd.FinalVerdict ?? "",
    }, ct);
    await NotifyActivityOwnerAsync(
      execution,
      ENotificationCategory.Error,
      "Atividade falhou",
      $"A execucao da atividade falhou: {cmd.Reason}",
      ct);
    return execution.ToDto();
  }

  /// <summary>
  /// Marca a decisao de parar. Quem executa percebe no proprio ciclo de posse (RIC-227,
  /// Frente 6).
  ///
  /// <para>Execucao que ja terminou nao e cancelada: sobrescrever um desfecho real por um
  /// clique atrasado apagaria o que de fato aconteceu. Nesse caso, devolve o estado atual sem
  /// alterar nada.</para>
  /// </summary>
  public async Task<ExecutionDto> Handle(CancelExecutionCommand cmd, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(cmd.Reason))
      throw new ArgumentException("Reason is required.", nameof(cmd.Reason));

    var execution = await Load(cmd.ExecutionId, ct);

    if (execution.IsInTerminalState)
    {
      _logger.LogInformation(
        "Cancelamento ignorado: execucao {Id} ja estava em {Status}.",
        execution.Id, execution.Status);
      return execution.ToDto();
    }

    var actor = Guid.TryParse(cmd.ActorUserId, out var actorId) ? actorId : (Guid?)null;
    execution.CancelRequested(cmd.Reason, actor);

    await _repository.UpdateAsync(execution, ct);
    await SyncActivityFromExecutionAsync(execution, ct);
    await Audit(AuditAction.WorkflowActivityFailed, cmd.ActorUserId, cmd.ActorEmail, execution, new()
    {
      ["reason"] = cmd.Reason,
      ["cancelled"] = "true",
    }, ct);
    await NotifyActivityOwnerAsync(
      execution,
      ENotificationCategory.Warning,
      "Execucao cancelada",
      $"A execucao da atividade foi cancelada: {cmd.Reason}",
      ct);

    return execution.ToDto();
  }

  public async Task<ExecutionDto> Handle(RecordHookEventCommand cmd, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(cmd.HookName))
      throw new ArgumentException("HookName is required.", nameof(cmd.HookName));
    if (string.IsNullOrWhiteSpace(cmd.Status))
      throw new ArgumentException("Status is required.", nameof(cmd.Status));

    var execution = await Load(cmd.ExecutionId, ct);
    var startedAt = (cmd.StartedAt ?? DateTime.UtcNow).ToUniversalTime();
    var completedAt = (cmd.CompletedAt ?? startedAt).ToUniversalTime();
    var output = string.IsNullOrEmpty(cmd.Output) ? null
      : (cmd.Output!.Length > 2000 ? cmd.Output[..2000] : cmd.Output);
    var error = string.IsNullOrEmpty(cmd.Error) ? null
      : (cmd.Error!.Length > 2000 ? cmd.Error[..2000] : cmd.Error);

    if (IsNotableHookStatus(cmd.Status))
    {
      execution.AddActionResult("Hook", cmd.HookName.Trim(), cmd.Status.Trim(),
        output, error, startedAt, completedAt);
      await _repository.UpdateAsync(execution, ct);
    }

    var hookEvent = Domain.Aggregates.Hooks.HookEvent.Create(
      cmd.HookName, cmd.Status, output, error, startedAt, completedAt,
      cmd.ExecutionId.ToString(), sessionId: null, actorUserId: cmd.ActorUserId, projectId: execution.ProjectId);
    await _hookEventRepository.AddAsync(hookEvent, ct);

    return execution.ToDto();
  }

  /// <summary>
  /// Status de hook que entra na execucao: tudo que nao e "ok" (aviso, bloqueio), que e o que a
  /// timeline da atividade mostra. O hook "ok" dispara a cada tool call: embuti-lo fazia o
  /// documento crescer sem limite (4.903 acoes, ~1 MB na RIC-282) e cada disparo regravava tudo,
  /// estourando o timeout do hook e das tools do gateway. A telemetria completa fica em hook_events.
  /// </summary>
  internal static bool IsNotableHookStatus(string status)
    => !string.Equals(status.Trim(), "ok", StringComparison.OrdinalIgnoreCase);

  private Task Audit(
    string action,
    string? actorUserId,
    string? actorEmail,
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    Dictionary<string, string> details,
    CancellationToken ct)
  {
    var (actorId, email) = WorkflowAuditActor.Resolve(actorUserId, actorEmail);
    details["executionId"] = execution.Id.ToString();
    if (!string.IsNullOrWhiteSpace(execution.Issue))
      details["issue"] = execution.Issue!;
    return _auditLog.RecordAsync(action, actorId, email, details: details, ct: ct);
  }

  private async Task<Domain.Aggregates.Workflow.WorkflowExecution> Load(Guid id, CancellationToken ct)
    => await _repository.GetByIdAsync(id, ct)
       ?? throw new ExecutionNotFoundException(id.ToString());
}
