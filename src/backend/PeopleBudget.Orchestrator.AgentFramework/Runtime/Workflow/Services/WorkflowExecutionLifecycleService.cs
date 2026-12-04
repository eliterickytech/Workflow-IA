using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;

public class WorkflowExecutionLifecycleService : IWorkflowExecutionLifecycleService
{
  private readonly IWorkflowExecutionRepository _executionRepository;
  private readonly IWorkspaceResolver _workspaceResolver;
  private readonly IGitBranchWorkspaceMaterializer _gitBranchMaterializer;
  private readonly IRepositoryImplementationRunner _implementationRunner;
  private readonly IRepositoryBuildRunner _buildRunner;
  private readonly IRepositoryTestRunner _testRunner;
  private readonly IRagMemoryDistiller _memoryDistiller;
  private readonly ILogger<WorkflowExecutionLifecycleService> _logger;
  private readonly Application.Interfaces.Integrations.IDeliveryTrackerPublisher? _deliveryTracker;
  private readonly Application.Interfaces.Execution.IExecutionChecklistService? _checklist;
  private readonly IRepositoryDeliveryWorkspaceResolver? _deliveryWorkspace;

  public WorkflowExecutionLifecycleService(
    IWorkflowExecutionRepository executionRepository,
    IWorkspaceResolver workspaceResolver,
    IGitBranchWorkspaceMaterializer gitBranchMaterializer,
    IRepositoryImplementationRunner implementationRunner,
    IRepositoryBuildRunner buildRunner,
    IRepositoryTestRunner testRunner,
    IRagMemoryDistiller memoryDistiller,
    ILogger<WorkflowExecutionLifecycleService> logger,
    Application.Interfaces.Integrations.IDeliveryTrackerPublisher? deliveryTracker = null,
    Application.Interfaces.Execution.IExecutionChecklistService? checklist = null,
    IRepositoryDeliveryWorkspaceResolver? deliveryWorkspace = null)
  {
    _deliveryWorkspace = deliveryWorkspace;
    _deliveryTracker = deliveryTracker;
    _checklist = checklist;
    _executionRepository = executionRepository;
    _workspaceResolver = workspaceResolver;
    _gitBranchMaterializer = gitBranchMaterializer;
    _implementationRunner = implementationRunner;
    _buildRunner = buildRunner;
    _testRunner = testRunner;
    _memoryDistiller = memoryDistiller;
    _logger = logger;
  }

  public async Task ResolveWorkspaceAsync(
    WorkflowExecution execution,
    IReadOnlyCollection<string> projects,
    string activity,
    UserId? userId,
    CancellationToken ct)
  {
    var startedAt = DateTime.UtcNow;

    try
    {
      var workspace = await _workspaceResolver.ResolveAsync(
        execution.Id, projects, activity, userId, ct, execution.ProjectId);
      execution.SetWorkspace(workspace);

      var repositoryStatus = string.IsNullOrWhiteSpace(workspace.RepositoryPath)
        ? "Workspace created, repository unresolved."
        : $"Workspace created. Repository: {workspace.RepositoryPath}";

      execution.AddActionResult(
        "workspace.resolve",
        string.Join(", ", projects),
        string.IsNullOrWhiteSpace(workspace.RepositoryPath) ? "Partial" : "Success",
        repositoryStatus,
        null,
        startedAt,
        DateTime.UtcNow);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      execution.AddActionResult(
        "workspace.resolve",
        string.Join(", ", projects),
        "Failed",
        null,
        ex.Message,
        startedAt,
        DateTime.UtcNow);
      await _executionRepository.UpdateAsync(execution, ct);
      throw;
    }

    await _executionRepository.UpdateAsync(execution, ct);
  }

  /// <summary>
  /// Monta o checklist obrigatorio da execucao (criterios de aceite da ISSUE) e materializa a branch.
  /// Branch criada aqui marca o item fixo da branch; quando quem cria e o agente (skill
  /// git-branch-setup), ele marca com evidencia.
  /// </summary>
  public async Task MaterializeBranchAsync(
    WorkflowExecution execution,
    CancellationToken ct)
  {
    await ChecklistAsync(() => _checklist!.EnsureAsync(execution.Id, ct), execution, "montagem", ct);
    if (_checklist is not null) await _checklist.SynchronizePlanAsync(execution.Id, ct);

    if (execution.Workspace is null)
      return;

    var branchResult = await ExecuteRepositoryActionAsync(
      execution,
      execution.Workspace,
      workspace => _gitBranchMaterializer.MaterializeAsync(workspace, ct),
      "repository.branch.materialize",
      ct);

    if (string.Equals(branchResult.Status, "Failed", StringComparison.OrdinalIgnoreCase))
      throw new DomainException(branchResult.Error ?? "Git branch materialization failed.");

    if (string.Equals(branchResult.Status, "Success", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(execution.Workspace.WorkingBranch))
      await ChecklistAsync(() => _checklist!.MarkSystemAsync(execution.Id, EChecklistItemKind.Branch,
        $"Branch {execution.Workspace.WorkingBranch} materializada pelo Portal: {branchResult.Output}", ct),
        execution, "branch", ct);
  }

  /// <summary>Operacao do checklist que nunca derruba a execucao: falha vira acao registrada.</summary>
  private async Task ChecklistAsync<T>(
    Func<Task<T>> operation, WorkflowExecution execution, string what, CancellationToken ct)
  {
    if (_checklist is null) return;
    var startedAt = DateTime.UtcNow;
    try
    {
      await operation();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Checklist ({What}) falhou para a execucao {ExecutionId}.", what, execution.Id);
      execution.AddActionResult("checklist." + what, execution.Issue ?? execution.Id.ToString(), "Failed",
        null, ex.Message, startedAt, DateTime.UtcNow);
    }
  }

  /// <summary>
  /// Fim do workflow no Portal: os PRs do campo <c>prs</c> e o comentario de entrega confirmado marcam os
  /// itens fixos. Pendencias sao registradas e impedem a transicao para concluida.
  /// </summary>
  private async Task SyncChecklistOnDeliveryAsync(
    WorkflowExecution execution,
    Application.Interfaces.Integrations.DeliveryTrackerPublication? publication,
    CancellationToken ct)
  {
    if (_checklist is null) return;
    var urls = publication?.PullRequestUrls ?? [];
    if (urls.Count > 0)
      await ChecklistAsync(() => _checklist.MarkSystemAsync(execution.Id, EChecklistItemKind.PullRequest,
        "PR(s): " + string.Join(" ", urls), ct), execution, "pull-request", ct);
    if (publication is { Outcome: Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Created
          or Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Updated
          or Application.Interfaces.Integrations.EDeliveryTrackerOutcome.AlreadyCommented })
      await ChecklistAsync(() => _checklist.MarkSystemAsync(execution.Id, EChecklistItemKind.TrackerComment,
        $"Comentario de entrega {publication.CommentId ?? "?"} na {execution.Issue}: {publication.Detail}", ct),
        execution, "tracker-comment", ct);

    var startedAt = DateTime.UtcNow;
    try
    {
      await _checklist.EnsureCompleteAsync(execution.Id, ct);
    }
    catch (Application.Interfaces.Execution.ExecutionChecklistPendingException pending)
    {
      execution.RecordFinalDecision(EStepVerdict.Blocked);
      execution.AddActionResult("checklist.verify", execution.Issue ?? execution.Id.ToString(), "Failed",
        null, pending.Message, startedAt, DateTime.UtcNow);
      if (!execution.HumanHandoffsRequired) throw;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Conferencia do checklist falhou para a execucao {ExecutionId}.", execution.Id);
      execution.RecordFinalDecision(EStepVerdict.Blocked);
      execution.AddActionResult("checklist.verify", execution.Issue ?? execution.Id.ToString(), "Failed",
        null, ex.Message, startedAt, DateTime.UtcNow);
      if (!execution.HumanHandoffsRequired) throw;
    }
  }

  public async Task RunRepositoryPostExecutionGatesAsync(
    WorkflowExecution execution,
    CancellationToken ct)
  {
    if (execution.Status != EExecutionStatus.Running) return;
    if (execution.HumanHandoffsRequired) return;
    execution.EnsureDeliveryAccepted();
    var implementations = execution.Steps.Where(s => s.RanAgent && IsImplementer(s.AgentName)).GroupBy(s => s.StepOrder).Select(g => g.Last()).ToList();
    if (implementations.Count > 0)
    {
      var review = execution.Steps.LastOrDefault(s => s.RanAgent && s.AgentName == "CodeReviewer");
      if (review is null || StepVerdictReader.Read(review.Fields) != EStepVerdict.Delivered)
        throw new StepDeliveryException("Parecer tecnico atual e aprovado do CodeReviewer nao encontrado nesta execucao.");
      foreach (var step in implementations)
      {
        var receipt = execution.Actions.LastOrDefault(a => a.ActionType == "repository.delivery" && a.Target == $"{step.AgentName}:{step.StepOrder}");
        if (receipt is not { Status: "Success", Output: not null } || receipt.CompletedAt < step.CompletedAt)
          throw new StepDeliveryException($"Etapa {step.StepOrder} sem validacao atual de build e testes pelo runtime.");
        var previous = System.Text.Json.JsonSerializer.Deserialize<RepositoryRevisionInfo>(receipt.Output)!;
        var current = await (_deliveryWorkspace ?? throw new StepDeliveryException("Validador de checkout indisponivel."))
          .ResolveAsync(previous.Workspace, previous.Workspace.RepositoryPath, ct);
        if (current.Fingerprint != previous.Fingerprint)
          await ValidateImplementationAsync(execution, step.AgentName, step.StepOrder, previous.Workspace, step.Fields, ct, editedDirectly: true);
      }
      return;
    }
    if (execution.Workspace is null)
      return;

    var buildResult = await ExecuteRepositoryActionAsync(
      execution,
      execution.Workspace,
      workspace => _buildRunner.RunAsync(workspace, ct),
      "repository.build",
      ct);

    if (string.Equals(buildResult.Status, "Failed", StringComparison.OrdinalIgnoreCase))
      throw new DomainException(buildResult.Error ?? "Repository build failed.");

    var testResult = await ExecuteRepositoryActionAsync(
      execution,
      execution.Workspace,
      workspace => _testRunner.RunAsync(workspace, ct),
      "repository.test",
      ct);

    if (string.Equals(testResult.Status, "Failed", StringComparison.OrdinalIgnoreCase))
      throw new DomainException(testResult.Error ?? "Repository tests failed.");
  }

  private static bool IsImplementer(string name) => name is "ExpertDeveloper" or "FrontendSpecialist";

  public async Task ValidateStageChecklistAsync(WorkflowExecution execution, int stepOrder, CancellationToken ct)
  {
    if (_checklist is null) return;
    try { await _checklist.EnsureStageCompleteAsync(execution.Id, stepOrder, ct); }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      execution.RecordFinalDecision(EStepVerdict.Blocked);
      if (execution.HumanHandoffsRequired)
      {
        execution.RecordTechnicalAdvisory(stepOrder, ex.Message, "checklist");
        return;
      }
      throw new StepDeliveryException(ex.Message);
    }
  }

  public async Task ValidateImplementationAsync(WorkflowExecution execution, string agentName, int stepOrder,
    ExecutionWorkspaceInfo? workspace, IReadOnlyDictionary<string, IReadOnlyList<string>>? fields, CancellationToken ct,
    string? output = null, bool editedDirectly = false)
  {
    if (!IsImplementer(agentName)) return;
    var started = DateTime.UtcNow;
    var target = $"{agentName}:{stepOrder}";
    try
    {
      if (workspace is null || _deliveryWorkspace is null) throw new StepDeliveryException("Workspace/validador de entrega indisponivel.");
      if (_checklist is not null && await _checklist.EnsureAsync(execution.Id, ct) is { StagePolicyVersion: 0 } checklist)
      {
        var tasks = checklist.Items.Where(item => item.Kind == "Step").ToList();
        if (tasks.Count == 0 || tasks.Any(item => !item.Checked))
          throw new StepDeliveryException("Registre as tarefas implementadas com checklist_set_steps e marque cada tarefa com checklist_check e evidencia antes de avancar para Code Review. Criterios de aceite permanecem separados.");
      }
      var deliveredPath = fields?.FirstOrDefault(p => p.Key.Equals("repository_path", StringComparison.OrdinalIgnoreCase)).Value?.SingleOrDefault();
      var revision = await _deliveryWorkspace.ResolveAsync(workspace, deliveredPath, ct);
      if (editedDirectly)
        execution.AddActionResult("repository.implement", revision.Workspace.RepositoryPath, "Skipped",
          "Aplicador legado nao utilizado: a CLI edita arquivos diretamente. Esta acao nao comprova implementacao; build/testes e revisao verificam a entrega.", null, started, DateTime.UtcNow);
      else if (!string.IsNullOrWhiteSpace(output))
      {
        var patch = await ExecuteRepositoryActionAsync(execution, revision.Workspace, w => _implementationRunner.RunAsync(w, output, ct), "repository.implement", ct);
        if (patch.Status == "Failed") throw new StepDeliveryException(patch.Error ?? "Aplicacao do patch falhou.");
        revision = await _deliveryWorkspace.ResolveAsync(workspace, deliveredPath, ct);
      }
      var build = await ExecuteRepositoryActionAsync(execution, revision.Workspace, w => _buildRunner.RunAsync(w, ct), "repository.build", ct);
      if (build.Status != "Success") throw new StepDeliveryException($"Build nao comprovado ({build.Status}): {build.Error ?? build.Output}");
      var tests = await ExecuteRepositoryActionAsync(execution, revision.Workspace, w => _testRunner.RunAsync(w, ct), "repository.test", ct);
      if (tests.Status != "Success") throw new StepDeliveryException($"Testes nao comprovados ({tests.Status}): {tests.Error ?? tests.Output}");
      var after = await _deliveryWorkspace.ResolveAsync(workspace, deliveredPath, ct);
      if (after.Fingerprint != revision.Fingerprint) throw new StepDeliveryException("O codigo mudou durante build/testes. Validar novamente a revisao atual.");
      execution.AddActionResult("repository.delivery", target, "Success", System.Text.Json.JsonSerializer.Serialize(after), null, started, DateTime.UtcNow);
      await _executionRepository.UpdateAsync(execution, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      execution.AddActionResult("repository.delivery", target, "Failed", null, ex.Message, started, DateTime.UtcNow);
      execution.RecordFinalDecision(EStepVerdict.Blocked);
      if (execution.HumanHandoffsRequired) execution.RecordTechnicalAdvisory(stepOrder, ex.Message, "build-tests");
      await _executionRepository.UpdateAsync(execution, ct);
      if (execution.HumanHandoffsRequired) return;
      throw new StepDeliveryException(ex.Message);
    }
  }

  public async Task ApplyImplementationAsync(
    WorkflowExecution execution,
    string output,
    CancellationToken ct)
  {
    if (execution.Workspace is null)
      return;

    var implementationResult = await ExecuteRepositoryActionAsync(
      execution,
      execution.Workspace,
      workspace => _implementationRunner.RunAsync(workspace, output, ct),
      "repository.implement",
      ct);

    if (string.Equals(implementationResult.Status, "Failed", StringComparison.OrdinalIgnoreCase))
      throw new DomainException(implementationResult.Error ?? "Repository implementation failed.");
  }

  /// <summary>
  /// Grava a ENTREGA do passo no endereco estavel da atividade — <c>data/{slug}/out/{ISSUE}</c>
  /// (RIC-227, Frente 14).
  ///
  /// <para>Antes ia para <c>ArtifactsPath</c>, a area descartavel da execucao: contexto de
  /// negocio, SDD, ADRs e ata de cada rodada caiam num diretorio diferente, nada ficava
  /// versionado e duas execucoes da mesma issue nao se encontravam.</para>
  ///
  /// <para>Sem entrega resolvida, cai no antigo: gravar em lugar efemero e melhor que perder o
  /// trabalho.</para>
  /// </summary>
  public void SaveStepOutputArtifact(
    WorkflowExecution execution,
    WorkflowStep step,
    string output,
    string activity)
  {
    var fullPath = Application.Services.StepArtifactPath.Resolve(
      execution.Workspace, step.OutputArtifactPath, activity, step.AgentName);

    if (fullPath is null && step.AgentName == "CodeReviewer")
      throw new DomainException("CodeReviewer exige diretorio de entregas data/{slug}/out/{ISSUE} para salvar code-review.md.");
    if (fullPath is null)
      return;

    var directory = Path.GetDirectoryName(fullPath);
    if (!string.IsNullOrWhiteSpace(directory))
      Directory.CreateDirectory(directory);

    File.WriteAllText(fullPath, output, new System.Text.UTF8Encoding(false));
  }

  /// <summary>
  /// Comentario de entrega no tracker antes de concluir o workflow (ver
  /// <see cref="Application.Interfaces.Integrations.IDeliveryTrackerPublisher"/>). Falha do tracker
  /// fica registrada como acao <c>tracker.delivery-comment</c>; o checklist precisa ser conferido
  /// antes de emitir o evento de conclusao.
  /// </summary>
  public async Task PublishDeliveryToTrackerAsync(
    WorkflowExecution execution,
    CancellationToken ct)
  {
    if (execution.Status is not (EExecutionStatus.Running or EExecutionStatus.Completed))
      return;
    execution.EnsureDeliveryAccepted();
    if (_deliveryTracker is null)
    {
      await SyncChecklistOnDeliveryAsync(execution, null, ct);
      return;
    }

    var startedAt = DateTime.UtcNow;
    Application.Interfaces.Integrations.DeliveryTrackerPublication? publication = null;
    try
    {
      var result = await _deliveryTracker.PublishAsync(execution, ct);
      publication = result;
      if (result.Outcome != Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Skipped)
      {
        var failed = result.Outcome == Application.Interfaces.Integrations.EDeliveryTrackerOutcome.Failed;
        execution.AddActionResult(
          "tracker.delivery-comment",
          execution.Issue ?? execution.Id.ToString(),
          failed ? "Failed" : "Success",
          failed ? null : $"{result.Outcome}: {result.Detail}",
          failed ? result.Detail : null,
          startedAt,
          DateTime.UtcNow);
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Comentario de entrega no tracker falhou para a execucao {ExecutionId}.", execution.Id);
      execution.AddActionResult(
        "tracker.delivery-comment",
        execution.Issue ?? execution.Id.ToString(),
        "Failed",
        null,
        ex.Message,
        startedAt,
        DateTime.UtcNow);
    }

    await SyncChecklistOnDeliveryAsync(execution, publication, ct);
  }

  public async Task DistillMemoryAsync(
    WorkflowExecution execution,
    CancellationToken ct)
  {
    if (execution.Status == EExecutionStatus.Cancelled)
      return;

    var startedAt = DateTime.UtcNow;

    try
    {
      var result = await _memoryDistiller.DistillAsync(execution, ct);
      execution.AddActionResult(
        "memory.distill",
        execution.Id.ToString(),
        "Success",
        result.Summary,
        null,
        startedAt,
        DateTime.UtcNow);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      execution.AddActionResult(
        "memory.distill",
        execution.Id.ToString(),
        "Failed",
        null,
        ex.Message,
        startedAt,
        DateTime.UtcNow);
    }
  }

  public async Task PersistAsync(WorkflowExecution execution, CancellationToken ct)
  {
    await _executionRepository.UpdateAsync(execution, ct);
    if (_checklist is null) return;
    try { await _checklist.SynchronizePlanAsync(execution.Id, ct); }
    catch (Exception ex) when (ex is not OperationCanceledException && execution.IsInTerminalState)
    {
      _logger.LogError(ex, "Nao foi possivel sincronizar plan.md da execucao {ExecutionId} encerrada.", execution.Id);
      execution.AddActionResult("checklist.plan", "plan.md", "Failed", null, ex.Message, DateTime.UtcNow, DateTime.UtcNow);
      await _executionRepository.UpdateAsync(execution, ct);
    }
  }

  private async Task<RepositoryCommandResult> ExecuteRepositoryActionAsync(
    WorkflowExecution execution,
    ExecutionWorkspaceInfo workspace,
    Func<ExecutionWorkspaceInfo, Task<RepositoryCommandResult>> action,
    string fallbackActionType,
    CancellationToken ct)
  {
    var startedAt = DateTime.UtcNow;

    try
    {
      var result = await action(workspace);

      execution.AddActionResult(
        result.ActionType,
        result.Target,
        result.Status,
        result.Output,
        result.Error,
        result.StartedAt,
        result.CompletedAt ?? DateTime.UtcNow);

      await _executionRepository.UpdateAsync(execution, ct);
      return result;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      var failedResult = new RepositoryCommandResult(
        fallbackActionType,
        string.IsNullOrWhiteSpace(workspace.RepositoryPath) ? workspace.RootPath : workspace.RepositoryPath,
        "Failed",
        null,
        ex.Message,
        startedAt,
        DateTime.UtcNow);

      execution.AddActionResult(
        failedResult.ActionType,
        failedResult.Target,
        failedResult.Status,
        failedResult.Output,
        failedResult.Error,
        failedResult.StartedAt,
        failedResult.CompletedAt ?? DateTime.UtcNow);

      await _executionRepository.UpdateAsync(execution, ct);
      return failedResult;
    }
  }
}
