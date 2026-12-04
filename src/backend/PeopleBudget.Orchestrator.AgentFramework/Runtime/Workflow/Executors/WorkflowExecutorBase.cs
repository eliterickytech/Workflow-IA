using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;

public abstract class WorkflowExecutorBase
{
  protected WorkflowExecutorBase(
    IWorkflowRepository workflowRepository,
    IAgentRepository agentRepository,
    IWorkflowExecutionRepository executionRepository,
    ILlmKeyResolver llmKeyResolver,
    IUserRepository userRepository,
    IActivityContextResolver activityContextResolver,
    IWorkflowExecutionLifecycleService lifecycleService,
    IWorkflowStepRuntimeService stepRuntimeService,
    Application.Interfaces.Activities.IActivityExecutionSync? activitySync = null)
  {
    WorkflowRepository = workflowRepository;
    AgentRepository = agentRepository;
    ExecutionRepository = executionRepository;
    LlmKeyResolver = llmKeyResolver;
    UserRepository = userRepository;
    ActivityContextResolver = activityContextResolver;
    LifecycleService = lifecycleService;
    StepRuntimeService = stepRuntimeService;
    ActivitySync = activitySync;
  }

  /// <summary>
  /// Espelha na atividade o status da execucao (RIC-227).
  ///
  /// <para>A atividade nao tem status proprio: a tela mostra o da ultima execucao,
  /// denormalizado em <c>lastExecutionStatusId</c>. Ate aqui esse espelho so era atualizado ao
  /// decidir um gate ou aprovar um passo — nenhum dos dois acontece quando o worker COMECA.
  /// Resultado: a atividade ficava "Pendente" na tela com a execucao ja em andamento, e so
  /// mudava quando alguem aprovava alguma coisa.</para>
  /// </summary>
  protected Application.Interfaces.Activities.IActivityExecutionSync? ActivitySync { get; }

  protected IWorkflowRepository WorkflowRepository { get; }
  protected IAgentRepository AgentRepository { get; }
  protected IWorkflowExecutionRepository ExecutionRepository { get; }
  protected ILlmKeyResolver LlmKeyResolver { get; }
  protected IUserRepository UserRepository { get; }
  protected IActivityContextResolver ActivityContextResolver { get; }
  protected IWorkflowExecutionLifecycleService LifecycleService { get; }
  protected IWorkflowStepRuntimeService StepRuntimeService { get; }

  public async Task<Domain.Aggregates.Workflow.WorkflowExecution> ExecuteAsync(
    WorkflowId workflowId,
    string sprint,
    string activity,
    string context,
    List<string> projects,
    UserId? userId = null,
    Guid? activityId = null,
    Guid? projectId = null,
    string? projectName = null,
    Guid? llmProviderOverrideId = null,
    string? executionRouteMode = null,
    CancellationToken ct = default)
  {
    var workflow = await WorkflowRepository.GetByIdAsync(workflowId, ct)
      ?? throw new WorkflowNotFoundException(workflowId.Value.ToString());

    var user = userId is not null
      ? await UserRepository.GetByIdAsync(userId, ct)
      : null;

    var resolvedContext = await ActivityContextResolver.ResolveAsync(
      activity, context, userId?.Value.ToString(), ct);
    var execution = Domain.Aggregates.Workflow.WorkflowExecution.Start(
      workflowId,
      sprint,
      activity,
      resolvedContext,
      projects,
      ownerUserId: userId?.Value.ToString(),
      ownerEmail: user?.MembershipForProjectOrFirst(projectId?.ToString())?.Email ?? user?.PrimaryEmail,
      activityId: activityId,
      projectId: projectId,
      projectName: projectName,
      llmProviderOverrideId: llmProviderOverrideId,
      executionRouteMode: executionRouteMode);

    await ExecutionRepository.AddAsync(execution, ct);

    return await DriveAsync(
      workflow, execution, user, activity, resolvedContext, projects, userId, startAfterStep: 0, ct);
  }

  /// <summary>
  /// Conduz uma execucao JA REIVINDICADA pelo worker (RIC-119). O disparo apenas enfileira; quem
  /// chega aqui e o worker, com um token proprio — nao mais o do request HTTP, cujo cancelamento
  /// derrubava a execucao quando o usuario saia da tela.
  ///
  /// O contexto e resolvido AQUI, e nao no disparo, para o request nao pagar a resolucao.
  ///
  /// Serve tambem a RETOMADA: execucao que voltou para a fila apos aprovacao de gate ja tem
  /// steps concluidos, e continua do ultimo — nao reexecuta o que ja rodou.
  ///
  /// Usa <c>ActivityName</c> como rotulo da atividade: e o campo PERSISTIDO. `Activity` existe
  /// no agregado mas historicamente nao ia para o banco, entao chegava vazio no worker — o que
  /// so aparece quando quem conduz e outro processo.
  ///
  /// A PREPARACAO tambem e protegida: falhar ao resolver workflow, usuario ou contexto precisa
  /// ENCERRAR a execucao. Sem isso ela ficava `Running` com posse e sem motivo, pendurada para
  /// sempre — exatamente a orfandade que esta atividade existe para eliminar.
  /// </summary>
  public async Task<Domain.Aggregates.Workflow.WorkflowExecution> RunClaimedAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(execution);

    Domain.Aggregates.Workflow.Workflow workflow;
    Domain.Aggregates.User.User? user;
    UserId? userId;
    string resolvedContext;

    var activityLabel = !string.IsNullOrWhiteSpace(execution.ActivityName)
      ? execution.ActivityName!
      : execution.Activity ?? string.Empty;

    try
    {
      workflow = await WorkflowRepository.GetByIdAsync(execution.WorkflowId, ct)
        ?? throw new WorkflowNotFoundException(execution.WorkflowId.Value.ToString());

      userId = Guid.TryParse(execution.OwnerUserId, out var owner) ? new UserId(owner) : null;
      user = userId is not null ? await UserRepository.GetByIdAsync(userId, ct) : null;

      resolvedContext = await ActivityContextResolver.ResolveAsync(
        activityLabel, execution.Context, execution.OwnerUserId, ct);
    }
    catch (OperationCanceledException)
    {
      execution.Cancel();
      await FinalizeExecutionAsync(execution, ct);
      return execution;
    }
    catch (Exception ex)
    {
      if (ex is StepDeliveryException or StepContractException) execution.RecordFinalDecision(EStepVerdict.Blocked);
      execution.Fail(DescribeFailure(ex));
      await FinalizeExecutionAsync(execution, ct);
      return execution;
    }

    var projects = execution.Projects.ToList();
    var startAfterStep = execution.Steps.MaxBy(step => step.StepOrder)?.StepOrder ?? 0;

    await MirrorStatusOnActivityAsync(execution, ct);

    return await DriveAsync(
      workflow, execution, user, activityLabel, resolvedContext, projects, userId,
      startAfterStep, ct);
  }

  /// <summary>
  /// Corpo unico da conducao, compartilhado pelo caminho sincrono legado e pelo worker. Manter os
  /// dois caminhos aqui evita que um evolua sem o outro — foi assim que a sincronizacao da
  /// atividade ficou faltando em um handler na RIC-118.
  /// </summary>
  private async Task<Domain.Aggregates.Workflow.WorkflowExecution> DriveAsync(
    Domain.Aggregates.Workflow.Workflow workflow,
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    Domain.Aggregates.User.User? user,
    string activity,
    string resolvedContext,
    List<string> projects,
    UserId? userId,
    int startAfterStep,
    CancellationToken ct)
  {
    try
    {
      execution.SnapshotPlan(workflow.Steps);
      if (workflow.HumanHandoffsRequired) execution.RequireHumanHandoffs();

      await LifecycleService.ResolveWorkspaceAsync(execution, projects, activity, userId, ct);
      await LifecycleService.MaterializeBranchAsync(execution, ct);
      await ExecuteWorkflowCoreAsync(workflow, execution, user, activity, resolvedContext, projects, startAfterStep, ct);
      if (execution.Status == EExecutionStatus.Running)
        await LifecycleService.RunRepositoryPostExecutionGatesAsync(execution, ct);

      if (execution.Status == EExecutionStatus.Running)
      {
        MarkStepsTheFlowSkipped(execution);
        await LifecycleService.PublishDeliveryToTrackerAsync(execution, ct);
        execution.Complete();
      }
    }
    catch (OperationCanceledException)
    {
      execution.Cancel();
    }
    catch (Exception ex)
    {
      if (ex is StepDeliveryException or StepContractException) execution.RecordFinalDecision(EStepVerdict.Blocked);
      execution.Fail(DescribeFailure(ex));
    }

    await FinalizeExecutionAsync(execution, ct);
    return execution;
  }

  public async Task<Domain.Aggregates.Workflow.WorkflowExecution> ResumeAsync(
    Guid executionId,
    CancellationToken ct = default)
  {
    var execution = await ExecutionRepository.GetByIdAsync(executionId, ct)
      ?? throw new DomainException($"Execution '{executionId}' not found.");

    if (execution.Status != EExecutionStatus.Failed &&
        execution.Status != EExecutionStatus.AwaitingApproval)
      throw new DomainException($"Cannot resume execution with status '{execution.Status}'.");

    var workflow = await WorkflowRepository.GetByIdAsync(execution.WorkflowId, ct)
      ?? throw new WorkflowNotFoundException(execution.WorkflowId.Value.ToString());

    var lastCompletedStep = execution.Steps.MaxBy(step => step.StepOrder)?.StepOrder ?? 0;

    execution.Resume();
    await ExecutionRepository.UpdateAsync(execution, ct);

    try
    {
      await ExecuteWorkflowCoreAsync(
        workflow,
        execution,
        user: null,
        execution.Activity,
        execution.Context,
        execution.Projects.ToList(),
        lastCompletedStep,
        ct);

      if (execution.Status == EExecutionStatus.Running)
        await LifecycleService.RunRepositoryPostExecutionGatesAsync(execution, ct);

      if (execution.Status == EExecutionStatus.Running)
      {
        MarkStepsTheFlowSkipped(execution);
        await LifecycleService.PublishDeliveryToTrackerAsync(execution, ct);
        execution.Complete();
      }
    }
    catch (OperationCanceledException)
    {
      execution.Cancel();
    }
    catch (Exception ex)
    {
      if (ex is StepDeliveryException or StepContractException) execution.RecordFinalDecision(EStepVerdict.Blocked);
      execution.Fail(DescribeFailure(ex));
    }

    await FinalizeExecutionAsync(execution, ct);
    return execution;
  }

  /// <summary>
  /// Deixa registrado, no encerramento, o que o fluxo NAO percorreu (RIC-227, Frente 3).
  ///
  /// Quando uma rota leva o fluxo por um atalho — por exemplo, pular a mesa redonda porque o
  /// refinamento publicado ja cobria o entendimento — as etapas contornadas sumiam da
  /// timeline. Olhando depois, ninguem distinguia "essa etapa foi pulada" de "essa etapa nao
  /// existe neste workflow".
  /// </summary>
  private static void MarkStepsTheFlowSkipped(Domain.Aggregates.Workflow.WorkflowExecution execution)
    => execution.MarkUnvisitedPlannedStepsAsSkipped(
      "Etapa nao percorrida: o fluxo seguiu por outra rota. O motivo da escolha esta na etapa "
      + "de decisao que a antecede.");

  /// <summary>
  /// Monta o motivo de falha exibido no Portal. Falha de CLI sozinha vira
  /// "terminou com exit code 1", que nao diz nada ao operador — o motivo real
  /// (sessao expirada, quota, flag invalida, provider nao instalado) esta no
  /// stdout/stderr capturado. Anexa a cauda desse output, limitada para nao
  /// inflar o documento da execucao.
  /// </summary>
  private static string DescribeFailure(Exception ex)
  {
    const int maxOutputChars = 2000;

    if (ex is not CliChatException cli || string.IsNullOrWhiteSpace(cli.Output))
      return ex.Message;

    var output = cli.Output.Trim();
    if (output.Length > maxOutputChars)
      output = string.Concat("[...]", output.AsSpan(output.Length - maxOutputChars));

    return $"{ex.Message}{Environment.NewLine}{Environment.NewLine}{output}";
  }

  protected async Task<Domain.Aggregates.Agent.Agent> LoadAgentAsync(AgentId agentId, CancellationToken ct)
  {
    return await AgentRepository.GetByIdAsync(agentId, ct)
      ?? throw new AgentNotFoundException(agentId.Value.ToString());
  }

  private async Task FinalizeExecutionAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    CancellationToken ct)
  {
    await LifecycleService.DistillMemoryAsync(execution, ct);
    await ExecutionRepository.UpdateAsync(execution, ct);
    await MirrorStatusOnActivityAsync(execution, ct);
  }

  /// <summary>
  /// Leva o status da execucao para a atividade, sem deixar o espelho derrubar o que espelha.
  ///
  /// <para>Falhar aqui nao pode custar a execucao: e denormalizacao de tela. O erro vira
  /// silencio deliberado — a proxima transicao tenta de novo, e a verdade continua sendo o
  /// documento da execucao.</para>
  /// </summary>
  private async Task MirrorStatusOnActivityAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    CancellationToken ct)
  {
    if (ActivitySync is null || execution.ActivityId is null)
      return;

    try
    {
      await ActivitySync.SyncAsync(execution, ct);
    }
    catch (Exception) when (ct.IsCancellationRequested is false)
    {
    }
  }

  protected abstract Task ExecuteWorkflowCoreAsync(
    Domain.Aggregates.Workflow.Workflow workflow,
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    Domain.Aggregates.User.User? user,
    string activity,
    string activityContext,
    List<string> projects,
    int startAfterStep,
    CancellationToken ct);
}
