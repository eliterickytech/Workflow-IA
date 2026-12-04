using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Executors;

/// <summary>
/// Executes a GroupChat step by running each sub-agent in round-robin sequence,
/// accumulating discussion context, and having the facilitator consolidate the output.
/// </summary>
public class GroupChatStepExecutor : IGroupChatStepExecutor
{
  private readonly IAgentRepository _agentRepo;
  private readonly IMafAgentComposer _composer;
  private readonly ILlmKeyResolver _llmKeyResolver;
  private readonly IAgentExecutionBackendResolver _backendResolver;

  public GroupChatStepExecutor(
    IAgentRepository agentRepo,
    IMafAgentComposer composer,
    ILlmKeyResolver llmKeyResolver,
    IAgentExecutionBackendResolver backendResolver,
    Application.Interfaces.Execution.IAgentWorkspaceEnvelope? workspaceEnvelope = null,
    IUserRepository? users = null)
  {
    _agentRepo = agentRepo;
    _composer = composer;
    _llmKeyResolver = llmKeyResolver;
    _backendResolver = backendResolver;
    _workspaceEnvelope = workspaceEnvelope;
    _users = users;
  }

  private readonly Application.Interfaces.Execution.IAgentWorkspaceEnvelope? _workspaceEnvelope;
  private readonly IUserRepository? _users;

  /// <summary>
  /// Deixa no workspace as skills DO PARTICIPANTE antes do turno dele (RIC-227, Frente 8).
  ///
  /// <para>O envelope era montado uma vez, para o agente do PASSO — que numa mesa redonda e o
  /// Facilitador, e ele nao tem skill nenhuma. Quem precisa de ferramenta e quem fala: um
  /// analista sem a skill de tracker nao consegue conferir a issue na fonte, e a falta so
  /// aparece no meio da discussao.</para>
  ///
  /// <para>Falha aqui nao derruba a mesa: rodar sem uma skill e degradacao, perder a discussao
  /// inteira e perda de trabalho.</para>
  /// </summary>
  private async Task MaterializeParticipantEnvelopeAsync(
    Agent participant,
    ExecutionWorkspaceInfoAggregate? workspace,
    Guid? executionProjectId,
    CancellationToken ct)
  {
    var root = workspace?.RootPath;
    if (_workspaceEnvelope is null || string.IsNullOrWhiteSpace(root))
      return;

    try
    {
      await _workspaceEnvelope.MaterializeAsync(participant, root, executionProjectId, ct);
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
    {
    }
  }

  public async Task<GroupChatResult> ExecuteAsync(
    Agent facilitatorAgent,
    WorkflowAggregate workflow,
    WorkflowStepAggregate step,
    string activity,
    string activityContext,
    List<string> projects,
    string? previousOutput,
    ResolvedLlmConfig llmConfig,
    ExecutionWorkspaceInfoAggregate? workspace,
    UserId? userId,
    Guid? executionId,
    Guid? executionProjectId,
    CancellationToken ct = default,
    Func<GroupChatTurnProgress, CancellationToken, Task>? onTurnStarted = null,
    Func<GroupChatTurnProgress, CancellationToken, Task>? onTurnCompleted = null,
    PeopleBudget.Orchestrator.Domain.Aggregates.User.User? user = null,
    string? routeModeOverride = null,
    AiProviderId? llmProviderOverrideId = null)
  {
    if (facilitatorAgent.SubAgentIds.Count == 0)
      throw new DomainException(
        $"Agent '{facilitatorAgent.Name}' has no sub-agents configured for GroupChat step {step.Order}.");

    if (user is null && userId is not null && _users is not null)
      user = await _users.GetByIdAsync(userId, ct);

    var subAgents = await ResolveSubAgentsAsync(facilitatorAgent, executionProjectId, ct);
    var turns = new List<GroupChatTurn>();
    var discussionLog = new List<string>();
    var totalTokens = 0;
    var totalCost = 0m;
    var turnIndex = 0;
    var totalTurns = subAgents.Count + 1;

    foreach (var subAgent in subAgents)
    {
      ct.ThrowIfCancellationRequested();
      turnIndex++;

      if (onTurnStarted is not null)
        await onTurnStarted(new GroupChatTurnProgress(turnIndex, totalTurns, subAgent.Name), ct);

      await MaterializeParticipantEnvelopeAsync(subAgent, workspace, executionProjectId, ct);

      var subAgentLlm = await _llmKeyResolver.ResolveAsync(subAgent, user, llmProviderOverrideId, ct);
      var discussionContext = BuildDiscussionContext(activityContext, discussionLog, previousOutput);

      var composed = await _composer.ComposeAsync(
        subAgent,
        workflow,
        step,
        activity,
        discussionContext,
        string.Empty,
        projects,
        previousOutput,
        workspace,
        ct,
        executionProjectId: executionProjectId);

      var backendResult = await _backendResolver.ExecuteAsync(
        new AgentExecutionRequest(
          subAgent,
          activity,
          discussionContext,
          projects,
          workflow,
          step,
          new ComposedPromptContext(composed.Instructions, composed.Messages, composed.EstimatedTokens),
          subAgentLlm,
          workspace,
          userId,
          executionId,
          RouteModeOverride: routeModeOverride,
          TurnIndex: turnIndex,
          ProjectId: executionProjectId,
          LlmProviderOverrideId: llmProviderOverrideId),
        ct);

      if (!backendResult.Success)
        throw new DomainException(
          $"GroupChat sub-agent '{subAgent.Name}' failed: {backendResult.Error}");

      var tokenEstimate = LlmUsageEstimator.TokensOf(
        backendResult.Usage,
        composed.Instructions + string.Join("\n\n", composed.Messages.Select(message => message.Text)),
        backendResult.Output);
      var costEstimate = LlmUsageEstimator.CostOf(backendResult.Usage);
      var costReported = LlmUsageEstimator.IsCostReported(backendResult.Usage);
      var turnUsage = LlmUsageEstimator.Detail(backendResult.Usage, backendResult.UsageSource);

      turns.Add(new GroupChatTurn(subAgent.Name, backendResult.Output, tokenEstimate, costEstimate, costReported, turnUsage));
      discussionLog.Add($"[{subAgent.Name}]:\n{backendResult.Output}");
      totalTokens += tokenEstimate;
      totalCost += costEstimate;

      if (onTurnCompleted is not null)
        await onTurnCompleted(
          new GroupChatTurnProgress(
            turnIndex, totalTurns, subAgent.Name, backendResult.Output, tokenEstimate, costEstimate, costReported, turnUsage),
          ct);
    }

    if (onTurnStarted is not null)
      await onTurnStarted(
        new GroupChatTurnProgress(totalTurns, totalTurns, $"{facilitatorAgent.Name} (consolidacao)"), ct);

    var consolidationContext = BuildConsolidationContext(activityContext, discussionLog, previousOutput);

    var facilitatorComposed = await _composer.ComposeAsync(
      facilitatorAgent,
      workflow,
      step,
      activity,
      consolidationContext,
      string.Empty,
      projects,
      previousOutput,
      workspace,
      ct,
      executionProjectId: executionProjectId);

    var consolidationResult = await _backendResolver.ExecuteAsync(
      new AgentExecutionRequest(
        facilitatorAgent,
        activity,
        consolidationContext,
        projects,
        workflow,
        step,
        new ComposedPromptContext(
          facilitatorComposed.Instructions,
          facilitatorComposed.Messages,
          facilitatorComposed.EstimatedTokens),
        llmConfig,
        workspace,
        userId,
        executionId,
        RouteModeOverride: routeModeOverride,
        TurnIndex: totalTurns,
        ProjectId: executionProjectId,
        LlmProviderOverrideId: llmProviderOverrideId),
      ct);

    if (!consolidationResult.Success)
      throw new DomainException(
        $"GroupChat facilitator '{facilitatorAgent.Name}' consolidation failed: {consolidationResult.Error}");

    var facilitatorTokens = LlmUsageEstimator.TokensOf(
      consolidationResult.Usage,
      facilitatorComposed.Instructions + string.Join("\n\n", facilitatorComposed.Messages.Select(message => message.Text)),
      consolidationResult.Output);
    var facilitatorCost = LlmUsageEstimator.CostOf(consolidationResult.Usage);
    var facilitatorCostReported = LlmUsageEstimator.IsCostReported(consolidationResult.Usage);
    var facilitatorUsage = LlmUsageEstimator.Detail(consolidationResult.Usage, consolidationResult.UsageSource);

    turns.Add(new GroupChatTurn(
      facilitatorAgent.Name,
      consolidationResult.Output,
      facilitatorTokens,
      facilitatorCost,
      facilitatorCostReported,
      facilitatorUsage));

    totalTokens += facilitatorTokens;
    totalCost += facilitatorCost;

    if (onTurnCompleted is not null)
      await onTurnCompleted(
        new GroupChatTurnProgress(
          totalTurns,
          totalTurns,
          $"{facilitatorAgent.Name} (consolidacao)",
          consolidationResult.Output,
          facilitatorTokens,
          facilitatorCost,
          facilitatorCostReported,
          facilitatorUsage),
        ct);

    return new GroupChatResult(consolidationResult.Output, totalTokens, totalCost, turns);
  }

  private async Task<IReadOnlyList<Agent>> ResolveSubAgentsAsync(
    Agent facilitatorAgent,
    Guid? executionProjectId,
    CancellationToken ct)
  {
    var subAgents = new List<Agent>();

    foreach (var subAgentId in facilitatorAgent.SubAgentIds)
    {
      var subAgent = await _agentRepo.GetByIdAsync(subAgentId, ct)
        ?? throw new AgentNotFoundException(subAgentId.Value.ToString());

      subAgent.ScopeToProject(executionProjectId);
      subAgents.Add(subAgent);
    }

    return subAgents;
  }

  /// <summary>
  /// Orcamento do historico da mesa por turno (RIC-227, Frente 14). Cabe a discussao inteira de
  /// uma atividade normal; passa disso quando alguem escreve tratado.
  /// </summary>
  private const int DiscussionBudgetChars = 12000;

  /// <summary>Quanto sobra de uma fala antiga quando o orcamento acaba. O suficiente para
  /// saber o que aquele especialista defendeu, nao para reproduzir o raciocinio.</summary>
  private const int TrimmedTurnChars = 1200;

  /// <summary>
  /// Contexto que cada participante recebe. O historico entra com ORCAMENTO, do mais recente
  /// para o mais antigo (RIC-227, Frente 14).
  ///
  /// <para>Antes ia a transcricao inteira a cada turno, e ela so cresce: numa mesa de quatro,
  /// medida em 03/08, o prompt foi de 30.200 para 41.720 caracteres — o ultimo participante
  /// lia quase o dobro do primeiro, e boa parte era fala que ele ja tinha lido no proprio
  /// turno anterior.</para>
  ///
  /// <para>As falas recentes entram inteiras porque e sobre elas que o participante responde;
  /// as antigas sao cortadas com marca explicita. Cortar em silencio faria o agente concluir
  /// que o colega nao disse mais nada.</para>
  /// </summary>
  private static string BuildDiscussionContext(
    string activityContext,
    IReadOnlyList<string> discussionLog,
    string? previousOutput)
  {
    var parts = new List<string> { activityContext };

    if (!string.IsNullOrWhiteSpace(previousOutput))
      parts.Add($"=== PREVIOUS STEP OUTPUT ===\n{previousOutput}");

    if (discussionLog.Count > 0)
    {
      parts.Add("=== ROUNDTABLE DISCUSSION SO FAR ===");
      parts.AddRange(FitToBudget(discussionLog));
    }

    return string.Join("\n\n", parts);
  }

  /// <summary>Ajusta o historico ao orcamento preservando as falas mais recentes.</summary>
  private static IReadOnlyList<string> FitToBudget(IReadOnlyList<string> discussionLog)
  {
    var total = discussionLog.Sum(turn => turn.Length);
    if (total <= DiscussionBudgetChars)
      return discussionLog;

    var kept = new LinkedList<string>();
    var used = 0;

    for (var index = discussionLog.Count - 1; index >= 0; index--)
    {
      var turn = discussionLog[index];

      if (used + turn.Length <= DiscussionBudgetChars)
      {
        kept.AddFirst(turn);
        used += turn.Length;
        continue;
      }

      kept.AddFirst(Trim(turn));
      used += TrimmedTurnChars;
    }

    return kept.ToList();
  }

  private static string Trim(string turn)
    => turn.Length <= TrimmedTurnChars
      ? turn
      : turn[..TrimmedTurnChars] + "\n[... fala truncada para caber no contexto; o texto completo "
        + "esta no artefato desta etapa ...]";

  private static string BuildConsolidationContext(
    string activityContext,
    IReadOnlyList<string> discussionLog,
    string? previousOutput)
  {
    var parts = new List<string> { activityContext };

    if (!string.IsNullOrWhiteSpace(previousOutput))
      parts.Add($"=== PREVIOUS STEP OUTPUT ===\n{previousOutput}");

    parts.Add("=== FULL ROUNDTABLE DISCUSSION ===");
    parts.AddRange(discussionLog);
    parts.Add("=== END OF DISCUSSION ===");
    parts.Add("Consolidate the above discussion into a single, coherent summary that captures all key decisions, recommendations, and action items from each participant.");

    return string.Join("\n\n", parts);
  }

}
