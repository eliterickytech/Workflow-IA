using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// Executor UNICO de workflows do orquestrador, nativo MAF: o dominio e
/// traduzido para um grafo Microsoft.Agents.AI.Workflows e executado
/// in-process (InProcessExecution). Substitui o executor sequencial e o de
/// grafo legados — a cadeia linear e apenas o grafo degenerado sem arestas.
///
/// O ciclo de vida em volta do grafo (criacao da execution, workspace,
/// branch, pos-gates, distill, Complete/Fail/Cancel) continua no
/// WorkflowExecutorBase — o WorkflowExecution do Mongo segue sendo a fonte
/// de verdade do Portal (o "checkpoint" de aprovacao/resume e o proprio
/// aggregate, como no legado).
/// </summary>
public class MafWorkflowExecutor : WorkflowExecutorBase, IWorkflowExecutor
{
  private readonly ILogger<MafWorkflowExecutor> _logger;
  private readonly ICliConcurrencyLimiter _hostCliLimiter;
  private readonly MafConcurrencyOptions _concurrency;
  private readonly IExecutionGateRepository _gateRepository;
  private readonly Application.Interfaces.Activities.IActivityImpactSync? _activityImpactSync;
  private readonly Application.Interfaces.Execution.IExecutionProgressStore? _progressStore;

  public MafWorkflowExecutor(
    IWorkflowRepository workflowRepository,
    IAgentRepository agentRepository,
    IWorkflowExecutionRepository executionRepository,
    ILlmKeyResolver llmKeyResolver,
    IUserRepository userRepository,
    IActivityContextResolver activityContextResolver,
    IWorkflowExecutionLifecycleService lifecycleService,
    IWorkflowStepRuntimeService stepRuntimeService,
    ICliConcurrencyLimiter hostCliLimiter,
    IExecutionGateRepository gateRepository,
    IOptions<MafConcurrencyOptions> concurrencyOptions,
    ILogger<MafWorkflowExecutor> logger,
    Application.Interfaces.Activities.IActivityImpactSync? activityImpactSync = null,
    Application.Interfaces.Activities.IActivityExecutionSync? activitySync = null,
    Application.Interfaces.Execution.IExecutionProgressStore? progressStore = null)
    : base(
      workflowRepository,
      agentRepository,
      executionRepository,
      llmKeyResolver,
      userRepository,
      activityContextResolver,
      lifecycleService,
      stepRuntimeService,
      activitySync)
  {
    _logger = logger;
    _hostCliLimiter = hostCliLimiter;
    _gateRepository = gateRepository;
    _concurrency = concurrencyOptions.Value;
    _activityImpactSync = activityImpactSync;
    _progressStore = progressStore;
  }

  protected override async Task ExecuteWorkflowCoreAsync(
    Domain.Aggregates.Workflow.Workflow workflow,
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    Domain.Aggregates.User.User? user,
    string activity,
    string activityContext,
    List<string> projects,
    int startAfterStep,
    CancellationToken ct)
  {
    if (workflow.HumanHandoffsRequired) execution.RequireHumanHandoffs();
    if (execution.HumanHandoffsRequired && execution.HumanFinalApproval && execution.AwaitingStepOrders.Count == 0)
      return;
    var perExecutionClis = workflow.ParallelFanOut
      ? _concurrency.MaxConcurrentBranchesPerExecution
      : 1;

    using var scope = new MafStepRunScope(
      workflow,
      execution,
      user,
      activity,
      activityContext,
      projects,
      LoadAgentAsync,
      LlmKeyResolver,
      StepRuntimeService,
      LifecycleService,
      ExecutionRepository,
      _gateRepository,
      _logger,
      ct,
      _hostCliLimiter,
      perExecutionClis,
      _activityImpactSync,
      _progressStore);

    var pendingOnEntry = string.Join(",", execution.AwaitingStepOrders);
    var readySteps = execution.HumanHandoffsRequired && workflow.ParallelFanOut
      ? execution.ConsumeReadyStepOrders() : new List<int>();
    var startAtStep = readySteps.Count > 0 ? readySteps[0] : execution.ConsumeAwaitingStepOrder();

    var mafWorkflow = MafWorkflowDefinitionBuilder.Build(scope, startAfterStep, startAtStep, readySteps);
    if (mafWorkflow is null)
      return;

    var lastStep = execution.Steps
      .OrderByDescending(step => step.StepOrder)
      .FirstOrDefault();

    _logger.LogInformation(
      "MafWorkflowExecutor: iniciando grafo MAF do workflow '{Workflow}' (startAfterStep={Start}, entrada={Entry}, pendentesLidos=[{Pending}]).",
      workflow.Name,
      startAfterStep,
      startAtStep is null ? "proximo por ordem" : $"passo {startAtStep} (rota)",
      pendingOnEntry);

    WorkflowHalt? halt = null;

    var handoffOutput = execution.HumanHandoffApprovals.LastOrDefault()?.Handoff.Output;
    var handoffFields = execution.HumanHandoffApprovals.LastOrDefault()?.Handoff.Fields;
    if (execution.HumanHandoffsRequired && readySteps.Count == 1
      && workflow.Steps.Any(s => s.Order == readySteps[0] && s.StepType == Domain.Enums.EStepType.Join))
    {
      var predecessors = execution.HumanHandoffApprovals
        .GroupBy(a => a.Handoff.StepOrder).Select(g => g.Last())
        .Where(a => a.Handoff.NextStepOrders.Contains(readySteps[0])).OrderBy(a => a.Handoff.StepOrder).ToList();
      handoffOutput = string.Join("\n\n", predecessors.Select(a => a.Handoff.Output));
      handoffFields = predecessors.SelectMany(a => a.Handoff.Fields ?? new Dictionary<string, IReadOnlyList<string>>())
        .GroupBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.SelectMany(f => f.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
    }
    var run = await InProcessExecution.RunStreamingAsync(
      mafWorkflow,
      StepTransition.Root(execution.HumanHandoffsRequired ? handoffOutput ?? lastStep?.Output : lastStep?.Output,
        execution.ConsumeApprovalFeedback(), execution.HumanHandoffsRequired ? handoffFields ?? lastStep?.Fields : lastStep?.Fields),
      sessionId: execution.Id.ToString(),
      cancellationToken: ct);

    await foreach (var evt in run.WatchStreamAsync(ct))
    {
      switch (evt)
      {
        case WorkflowOutputEvent output when output.Data is WorkflowHalt haltData:
          halt = haltData;
          break;

        case WorkflowErrorEvent error:
          ThrowUnwrapped(error.Exception);
          break;
      }
    }

    ct.ThrowIfCancellationRequested();

    if (halt is { AwaitingApproval: true })
      return;

    if (halt is { Failed: true })
      throw new DomainException(halt.Error ?? "Graph step failed.");
  }

  /// <summary>O runner MAF embrulha excecoes de handler ("Error invoking
  /// handler for ..."). Desembrulha ate a causa raiz para preservar a
  /// semantica do legado (FailureReason = mensagem original).</summary>
  private static void ThrowUnwrapped(Exception? exception)
  {
    var current = exception ?? new DomainException("Grafo MAF falhou sem excecao detalhada.");

    while (current.InnerException is not null
           && (current is System.Reflection.TargetInvocationException
               || current.GetType().Namespace?.StartsWith("Microsoft.Agents", StringComparison.Ordinal) == true))
      current = current.InnerException;

    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(current).Throw();
  }
}
