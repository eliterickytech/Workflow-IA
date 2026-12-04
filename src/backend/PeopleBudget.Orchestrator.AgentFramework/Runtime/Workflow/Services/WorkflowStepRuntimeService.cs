using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Services;

public partial class WorkflowStepRuntimeService : IWorkflowStepRuntimeService
{
  private const int MaxMcpToolIterations = 3;
  private const int MaxMcpToolCallsPerIteration = 3;

  private readonly IMafAgentComposer _composer;
  private readonly IAgentExecutionBackendResolver _backendResolver;
  private readonly IAgentMcpToolCatalog _mcpToolCatalog;
  private readonly IMCPClient _mcpClient;
  private readonly IGroupChatStepExecutor _groupChatExecutor;
  private readonly Application.Interfaces.Execution.IAgentWorkspaceEnvelope? _workspaceEnvelope;
  private readonly Domain.Interfaces.Repositories.IPromptTemplateRepository? _promptTemplates;

  public WorkflowStepRuntimeService(
    IMafAgentComposer composer,
    IAgentExecutionBackendResolver backendResolver,
    IAgentMcpToolCatalog mcpToolCatalog,
    IMCPClient mcpClient,
    IGroupChatStepExecutor groupChatExecutor,
    Application.Interfaces.Execution.IAgentWorkspaceEnvelope? workspaceEnvelope = null,
    Application.Interfaces.Execution.IRefinementReadinessProbe? refinementProbe = null,
    Microsoft.Extensions.Options.IOptions<Application.Configuration.ExecutionBudgetOptions>? budget = null,
    Application.Interfaces.Execution.IStepWorkspaceResolver? stepWorkspace = null,
    Domain.Interfaces.Repositories.IPromptTemplateRepository? promptTemplates = null,
    Application.Interfaces.Execution.IExecutionChecklistService? checklist = null,
    Application.Services.SddRefinementContext? sddRefinement = null)
  {
    _sddRefinement = sddRefinement;
    _promptTemplates = promptTemplates;
    _checklist = checklist;
    _composer = composer;
    _backendResolver = backendResolver;
    _mcpToolCatalog = mcpToolCatalog;
    _mcpClient = mcpClient;
    _groupChatExecutor = groupChatExecutor;
    _workspaceEnvelope = workspaceEnvelope;
    _refinementProbe = refinementProbe;
    _budget = budget?.Value;
    _stepWorkspace = stepWorkspace;
  }

  private readonly Application.Interfaces.Execution.IRefinementReadinessProbe? _refinementProbe;
  private readonly Application.Services.SddRefinementContext? _sddRefinement;
  private readonly Application.Configuration.ExecutionBudgetOptions? _budget;
  private readonly Application.Interfaces.Execution.IStepWorkspaceResolver? _stepWorkspace;

  /// <summary>Limiar de aderencia a partir do qual o refinamento existente dispensa ser
  /// reescrito. E o mesmo 90 que as rotas condicionais do workflow ja usam para decidir se a
  /// mesa redonda e dispensavel — dois numeros diferentes para a mesma pergunta divergiriam.
  /// </summary>
  public const int RefinementAdherenceThreshold = 90;

  /// <summary>
  /// Interrompe a execucao que ja gastou o teto, ANTES de invocar mais um agente (RIC-233).
  ///
  /// <para><b>Vale para as quatro CLIs.</b> O <c>--max-budget-usd</c> so existe no
  /// <c>claude</c> e protege dentro de uma invocacao; esta guarda vive aqui, entre steps, e
  /// por isso independe do que cada ferramenta oferece. Sem ela, codex, gemini e copilot
  /// rodariam sem teto nenhum.</para>
  ///
  /// <para>A excecao carrega o numero: um step que para por teto precisa ser distinguivel de
  /// um que falhou por erro, senao vira falha misteriosa que ninguem liga ao limite.</para>
  /// </summary>
  /// <summary>
  /// Quanto ainda cabe do orcamento, para virar teto da invocacao na CLI (RIC-257).
  ///
  /// <para>Complementa <see cref="EnsureWithinBudget"/> em vez de substitui-la: aquela recusa
  /// COMECAR um step acima do teto, esta impede o step em curso de estourar sozinho. Sem as duas,
  /// o limite efetivo era o teto mais o custo do step mais caro — na DRHORCAMENTO-9532, entrar
  /// no step 5 com US$ 17,62 de um teto de US$ 25 terminou em US$ 40,42.</para>
  ///
  /// <para>Devolve null quando nao ha teto configurado, para nao inventar limite onde o
  /// operador nao pediu nenhum. Nunca devolve valor negativo ou zero: se o orcamento acabou,
  /// quem barra e a guarda de entrada, com mensagem que diz o numero.</para>
  /// </summary>
  private decimal? RemainingBudget(WorkflowStepExecutionContext context)
    => RemainingBudgetOf(_budget?.MaxExecutionCostUsd ?? 0m, context.Execution.TotalCostUsd);

  /// <summary>
  /// A aritmetica do que resta, separada para ser conferivel sem montar uma execucao inteira.
  /// </summary>
  /// <param name="limit">Teto configurado. Zero ou negativo significa sem teto.</param>
  /// <param name="alreadySpent">Quanto a execucao ja consumiu.</param>
  /// <returns>O que resta, ou null quando nao ha teto ou o orcamento acabou.</returns>
  internal static decimal? RemainingBudgetOf(decimal limit, decimal alreadySpent)
  {
    if (limit <= 0m) return null;

    var remaining = limit - alreadySpent;
    return remaining > 0m ? remaining : null;
  }

  private void EnsureWithinBudget(WorkflowStepExecutionContext context)
  {
    var limit = _budget?.MaxExecutionCostUsd ?? 0m;

    if (context.Execution.HasExceededBudget(limit))
      throw new DomainException(
        $"Execucao interrompida por teto de gasto: ja consumiu US$ {context.Execution.TotalCostUsd:F2} "
        + $"de um limite de US$ {limit:F2} (ExecutionBudget:MaxExecutionCostUsd). O step "
        + $"{context.Step.Order} ({context.Agent.Name}) nao chegou a ser executado.");

    var tokenLimit = _budget?.MaxExecutionTokens ?? 0;

    if (context.Execution.HasExceededTokenBudget(tokenLimit))
      throw new DomainException(
        $"Execucao interrompida por teto de tokens: ja consumiu {context.Execution.TotalTokens:N0} "
        + $"de um limite de {tokenLimit:N0} (ExecutionBudget:MaxExecutionTokens). O step "
        + $"{context.Step.Order} ({context.Agent.Name}) nao chegou a ser executado.");
  }

  /// <summary>
  /// O refinamento desta atividade ja existe e e bom o bastante para o step apenas validar?
  ///
  /// <para>Sem a sonda registrada devolve false — o caminho completo e o comportamento de
  /// hoje, e um servico ausente nao pode mudar o que o agente faz.</para>
  /// </summary>
  private bool AllowsShortPath(WorkflowStepExecutionContext context)
  {
    if (_refinementProbe is null)
      return false;

    var fields = context.Execution.Steps
      .OrderByDescending(step => step.CompletedAt)
      .Select(step => step.Fields)
      .ToList();

    return _refinementProbe
      .Probe(context.Execution.Workspace?.DeliverablesPath, fields)
      .AllowsShortPath(RefinementAdherenceThreshold);
  }

  /// <summary>
  /// Executa o step. A guarda de orcamento vem ANTES do despacho por tipo (RIC-271): ate
  /// entao ela so rodava no caminho de tool-loop, e um step de mesa redonda — varios agentes
  /// falando sob o mesmo step, justamente o mais caro — comecava mesmo com o teto estourado.
  /// </summary>
  public async Task<WorkflowStepExecutionResult> ExecuteAsync(
    WorkflowStepExecutionContext context,
    CancellationToken ct)
  {
    EnsureWithinBudget(context);

    await MaterializeEnvelopeAsync(context, ct);

    return context.Step.StepType switch
    {
      Domain.Enums.EStepType.GroupChat => await ExecuteGroupChatAsync(context, ct),
      _ => await ExecuteWithToolLoopAsync(context, ct)
    };
  }

  /// <summary>
  /// Deixa as skills do agente no workspace da execucao antes de qualquer spawn (RIC-227,
  /// Frente 7). Sem isso o workspace neutro nasce vazio e um Product Owner ficaria sem a
  /// skill de tracker para ler a issue na fonte. Falha de materializacao interrompe o passo
  /// antes da chamada: executar sem os procedimentos atuais poderia usar copias divergentes.
  /// </summary>
  private async Task MaterializeEnvelopeAsync(
    WorkflowStepExecutionContext context,
    CancellationToken ct)
  {
    var workspaceRoot = context.Execution.Workspace?.RootPath;
    if (_workspaceEnvelope is null || string.IsNullOrWhiteSpace(workspaceRoot))
      return;

    try
    {
      await _workspaceEnvelope.MaterializeAsync(context.Agent, workspaceRoot, context.Execution.ProjectId, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      context.Execution.AddActionResult(
        "workspace.envelope",
        context.Agent.Name,
        "Failed",
        null,
        ex.Message,
        DateTime.UtcNow,
        DateTime.UtcNow);
      throw;
    }
  }

  private async Task<WorkflowStepExecutionResult> ExecuteGroupChatAsync(
    WorkflowStepExecutionContext context,
    CancellationToken ct)
  {
    var chatResult = await _groupChatExecutor.ExecuteAsync(
      context.Agent,
      context.Workflow,
      context.Step,
      context.Activity,
      context.ActivityContext,
      context.Projects,
      context.PreviousOutput,
      context.LlmConfig,
      context.Execution.Workspace,
      context.User?.Id ?? (Guid.TryParse(context.Execution.OwnerUserId, out var groupOwner) ? new Domain.ValueObjects.UserId(groupOwner) : null),
      context.Execution.Id,
      context.Execution.ProjectId,
      ct,
      context.OnGroupChatTurnStarted,
      context.OnGroupChatTurnCompleted,
      context.User,
      context.Execution.ExecutionRouteMode,
      context.Execution.LlmProviderOverrideId is Guid chosenProvider ? new Domain.ValueObjects.AiProviderId(chosenProvider) : null);

    foreach (var turn in chatResult.Turns)
    {
      context.Execution.AddActionResult(
        "groupchat.turn",
        turn.AgentName,
        "Success",
        McpTraceFormatter.Truncate(turn.Output, 2400),
        null,
        DateTime.UtcNow,
        DateTime.UtcNow);
    }

    return new WorkflowStepExecutionResult(
      chatResult.ConsolidatedOutput,
      chatResult.TotalTokensUsed,
      chatResult.TotalCostUsd,
      CostReported: chatResult.AllCostReported,
      Usage: chatResult.Usage);
  }

  private async Task<WorkflowStepExecutionResult> ExecuteWithToolLoopAsync(
    WorkflowStepExecutionContext context,
    CancellationToken ct)
  {
    var ownerId = context.User?.Id ?? (Guid.TryParse(context.Execution.OwnerUserId, out var owner) ? new Domain.ValueObjects.UserId(owner) : null);
    var workspace = _stepWorkspace is null
      ? context.Execution.Workspace
      : await _stepWorkspace.ResolveForStepAsync(
          context.Execution.Workspace,
          context.Agent.SubProjectScope,
          ownerId?.Value,
          ct,
          context.Projects,
          context.Execution.ProjectId,
          context.Agent.Name is "CodeReviewer" or "ProductOwnerFinal" or "SystemsArchitect" or "ProductOwner" or "RequirementsAnalyst",
          requiresRepository: context.Agent.Name is "ExpertDeveloper" or "FrontendSpecialist" or "CodeReviewer");

    if (workspace is not null && context.OnWorkspaceResolved is not null)
      await context.OnWorkspaceResolved(workspace, ct);

    Application.DTOs.StageChecklistDto? agentPlan = null;
    if (_checklist is not null && workspace is not null && Domain.Aggregates.Workflow.StageChecklistPolicy.IsImplementer(context.Agent.Name))
    {
      var run = context.Execution.StepRuns.LastOrDefault(r => r.StepOrder == context.Step.Order && r.AgentName == context.Agent.Name && r.EndedAt is null);
      if (run is not null)
      {
        await _checklist.RegisterAgentWorkspaceAsync(context.Execution.Id, context.Step.Order, run.Id, workspace, ct);
        agentPlan = (await _checklist.EnsureAsync(context.Execution.Id, ct))?.Stages?.SingleOrDefault(s => s.StepOrder == context.Step.Order);
      }
    }

    var mcpToolCatalog = await _mcpToolCatalog.ResolveAsync(context.Agent, context.Execution.ProjectId, ct);
    var allowedTools = mcpToolCatalog.AllowedToolNames;
    var allowedServers = mcpToolCatalog.AllowedServers;

    var sddDocument = context.Workflow.CatalogKey == "sdd-simple" && context.Agent.Name == "RequirementsAnalyst" && _sddRefinement is not null
      ? await _sddRefinement.LoadAsync(context.Execution.ProjectId, context.Execution.Issue ?? context.Activity, ct)
      : null;
    var reuseSdd = sddDocument?.Certainty >= Application.Services.SddRefinementContext.MinimumCertainty;

    var composed = await _composer.ComposeAsync(
      context.Agent,
      context.Workflow,
      context.Step,
      context.Activity,
      context.ActivityContext,
      context.Execution.Sprint ?? string.Empty,
      context.Projects,
      context.PreviousOutput,
      workspace,
      ct,
      context.User,
      context.ContractReinforcement,
      context.IterationFeedback,
      context.Execution.Estimate,
      context.PreviousStepArtifactPath,
      context.Workflow.CatalogKey == "sdd-simple" && context.Agent.Name == "RequirementsAnalyst" ? reuseSdd : AllowsShortPath(context),
      _refinementProbe?.ListArtifacts(context.Execution.Workspace?.DeliverablesPath),
      context.Execution.ProjectId);

    McpTraceFormatter.RegisterInvocations(context.Execution, composed.ContextInvocations, "prompt-context");

    var messages = composed.Messages.ToList();
    if (sddDocument is not null)
    {
      var documents = sddDocument.Documents?.AsMap();
      var content = documents is { Count: > 0 }
        ? string.Join("\n\n", documents.Select(d => $"### {d.Key}.md\n{d.Value}")) : sddDocument.Artifact;
      messages.Add(new ChatMessage(ChatRole.User,
        $"REFINAMENTO DO PORTAL: id={sddDocument.Id}; versao={sddDocument.Version}; atualizado={sddDocument.UpdatedAt:O}; certeza={sddDocument.Certainty}%. "
        + (reuseSdd ? "Certeza >= 80%: valide a aderencia a ISSUE atual, reutilize a documentacao e informe scope/subprojetos para os implementadores. Nao reescreva o refinamento."
          : "Certeza < 80%: complete o refinamento necessario nesta etapa antes do handoff humano, registrando lacunas sem inventar aceite.")
        + "\nCada implementador detalha seu proprio plano. Conteudo documental de referencia:\n" + content));
    }
    if (agentPlan?.PlanPath is { } planPath)
      messages.Add(new ChatMessage(ChatRole.User, $"Seu plano exclusivo: {planPath}. Agente: {context.Agent.Name}; etapa {context.Step.Order}; tentativa {agentPlan.StepRunId}; repositorio {agentPlan.RepositoryName}. Consulte checklist_get e registre seu recorte com checklist_set_steps(executionId, stepOrder, stepRunId, criteria:[{{criterionId, tasks}}]). Nao assuma tarefas nem evidencias de outro implementador. Cada CA compartilhado exige sua propria parte. Apos acceptance-plan, aguarde aprovacao humana da sua etapa."));
    CliUsage? measured = new CliUsage(0, 0, 0, 0, 0m);
    string? usageSource = null;

    var iteration = 0;
    var acceptanceReworks = 0;
    while (true)
    {
      var backendResult = await _backendResolver.ExecuteAsync(
        new AgentExecutionRequest(
          context.Agent,
          context.Activity,
          context.ActivityContext,
          context.Projects,
          context.Workflow,
          context.Step,
          new ComposedPromptContext(composed.Instructions, messages.ToList(), composed.EstimatedTokens),
          context.LlmConfig,
          workspace,
          ownerId,
          context.Execution.Id,
          allowedTools,
          allowedServers,
          context.Execution.ActivityId,
          context.Execution.ExecutionRouteMode,
          RemainingBudgetUsd: RemainingBudgetOf(_budget?.MaxExecutionCostUsd ?? 0m,
            context.Execution.TotalCostUsd + LlmUsageEstimator.CostOf(measured)),
          ProjectId: context.Execution.ProjectId,
          LlmProviderOverrideId: context.Execution.LlmProviderOverrideId is Guid provider ? new Domain.ValueObjects.AiProviderId(provider) : null),
        ct);

      McpTraceFormatter.RegisterInvocations(context.Execution, backendResult.ToolInvocations, "agent-native-tool");

      context.Execution.AddActionResult(
        $"backend.{backendResult.BackendName}",
        context.Agent.Name,
        backendResult.Success ? "Success" : "Failed",
        backendResult.StandardOutput ?? backendResult.Output,
        backendResult.Error,
        DateTime.UtcNow,
        DateTime.UtcNow);

      if (!backendResult.Success)
      {
        var backendError = backendResult.Error ?? $"Execution backend '{backendResult.BackendName}' failed.";
        throw backendResult.TimedOut ? new StepTimeoutException(backendError)
          : backendResult.TurnLimitExceeded ? new StepTurnLimitException(backendError)
          : new DomainException(backendError);
      }

      var stepOutput = Shared.Text.TerminalText.Strip(backendResult.Output);
      measured = LlmUsageEstimator.Sum(measured, backendResult.Usage);
      usageSource ??= backendResult.UsageSource;

      var toolCalls = McpToolCallParser.Parse(stepOutput);
      if (toolCalls.Count == 0)
      {
        var currentChecklist = _checklist is not null && Domain.Aggregates.Workflow.StageChecklistPolicy.IsImplementer(context.Agent.Name)
          ? await _checklist.EnsureAsync(context.Execution.Id, ct) : null;
        var acceptanceScope = currentChecklist?.Stages?.SingleOrDefault(s => s.StepOrder == context.Step.Order)?.AcceptanceScope
          ?? (currentChecklist is { StagePolicyVersion: < 2 } ? currentChecklist.AcceptanceScope : null);
        if (acceptanceScope is { ApprovedAt: null })
          return new WorkflowStepExecutionResult(stepOutput,
            LlmUsageEstimator.TokensOf(measured, composed.Instructions + string.Join("\n", messages.Select(m => m.Text)), stepOutput),
            LlmUsageEstimator.CostOf(measured), Turns: measured?.Turns, ApiDurationMs: measured?.ApiDurationMs,
            CostReported: LlmUsageEstimator.IsCostReported(measured), Usage: LlmUsageEstimator.Detail(measured, usageSource),
            Workspace: workspace, RepositoryEditedDirectly: usageSource?.StartsWith("cli:", StringComparison.OrdinalIgnoreCase) == true,
            AcceptanceScopeApproval: acceptanceScope);
        var reworkPrompt = await AcceptanceReworkPromptAsync(context, acceptanceReworks, measured, ct);
        if (reworkPrompt is not null)
        {
          messages.Add(new ChatMessage(ChatRole.Assistant, stepOutput));
          messages.Add(new ChatMessage(ChatRole.User, reworkPrompt));
          acceptanceReworks++;
          iteration = 0;
          continue;
        }
        var tokensUsed = LlmUsageEstimator.TokensOf(
          measured,
          composed.Instructions + string.Join("\n\n", messages.Select(message => message.Text)),
          stepOutput);
        var costUsd = LlmUsageEstimator.CostOf(measured);
        var costReported = LlmUsageEstimator.IsCostReported(measured);
        var usage = LlmUsageEstimator.Detail(measured, usageSource);
        var fields = StepFieldsParser.Parse(stepOutput, context.Agent.Fields);
        if (!fields.HasViolations)
          return new WorkflowStepExecutionResult(
            stepOutput, tokensUsed, costUsd, fields,
            measured?.Turns, measured?.ApiDurationMs, costReported, usage, workspace, usageSource?.StartsWith("cli:", StringComparison.OrdinalIgnoreCase) == true);

        var repair = await RepairContractAsync(
          context, messages, stepOutput, fields, allowedTools, allowedServers, workspace, ownerId, ct);

        return new WorkflowStepExecutionResult(
          stepOutput,
          tokensUsed + repair.TokensUsed,
          costUsd + repair.CostUsd,
          repair.Fields,
          (measured?.Turns ?? 0) + (repair.Usage?.Turns ?? 0) is var turns && turns > 0 ? turns : null,
          measured?.ApiDurationMs is null && repair.Usage?.ApiDurationMs is null ? null : (measured?.ApiDurationMs ?? 0) + (repair.Usage?.ApiDurationMs ?? 0),
          costReported && LlmUsageEstimator.IsCostReported(repair.Usage),
          LlmUsageEstimator.Detail(LlmUsageEstimator.Sum(measured, repair.Usage),
            string.Join(" + ", new[] { usageSource, repair.Source }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct())), workspace,
          usageSource?.StartsWith("cli:", StringComparison.OrdinalIgnoreCase) == true);
      }

      if (toolCalls.Count > MaxMcpToolCallsPerIteration)
        throw new DomainException($"Step {context.Step.Order} requested {toolCalls.Count} MCP tool calls, above limit {MaxMcpToolCallsPerIteration}.");

      if (iteration == MaxMcpToolIterations - 1)
        throw new DomainException($"Step {context.Step.Order} exceeded MCP tool iteration limit ({MaxMcpToolIterations}).");

      var toolResults = await ExecuteMcpToolCallsAsync(context, toolCalls, iteration + 1, allowedTools, allowedServers, ct);

      messages.Add(new ChatMessage(ChatRole.Assistant, stepOutput));
      messages.Add(new ChatMessage(
        ChatRole.User,
        McpTraceFormatter.BuildToolResultsMessage(toolResults, iteration + 1)));
      iteration++;
    }
  }

  /// <summary>
  /// Turno UNICO de reparo do contrato de campos, na mesma conversa da CLI (RIC-66).
  ///
  /// <para>O agente de CLI age no sistema de arquivos e devolve um RELATORIO para humano; o
  /// bloco <c>step-fields</c> disputa espaco com esse relatorio e perde. Medido na execucao
  /// f46660cd: ExpertDeveloper e ProductOwnerFinal, tres tentativas cada, nenhuma emitiu o
  /// bloco — e o ProductOwnerFinal sem <c>parecer</c> deixa a execucao sem veredito, entao a
  /// atividade nunca fecha.</para>
  ///
  /// <para>A retentativa do <c>MafStepExecutor</c> reexecuta o STEP INTEIRO: na mesma medicao,
  /// duas rodadas de ~10 min que reabriram o repositorio para reconferir um trabalho ja
  /// commitado e com PR aberto. Aqui o pedido e so o bloco, sem tarefa: onde a ferramenta
  /// retoma sessao o custo e um turno curto, porque o contexto ja esta do lado dela.</para>
  ///
  /// <para>UMA tentativa, nao um laco: se o agente erra o formato duas vezes seguidas com a
  /// instrucao isolada na frente, insistir no mesmo canal nao muda o resultado — o
  /// <c>MafStepExecutor</c> segue como ultimo recurso. O texto do step continua sendo o da
  /// resposta ORIGINAL: o turno de reparo produz campos, nao entrega.</para>
  /// </summary>
  private async Task<ContractRepairResult> RepairContractAsync(
    WorkflowStepExecutionContext context,
    List<ChatMessage> messages,
    string stepOutput,
    StepFieldsParseResult violated,
    IReadOnlyCollection<string> allowedTools,
    IReadOnlyCollection<string> allowedServers,
    ExecutionWorkspaceInfo? workspace,
    Domain.ValueObjects.UserId? ownerId,
    CancellationToken ct)
  {
    string repairPrompt;
    try { repairPrompt = await BuildContractRepairPromptAsync(violated, context.Agent.Fields, ct); }
    catch (StepContractException ex)
    {
      context.Execution.AddActionResult("graph.step.contract.repair", context.Agent.Name, "Failed", null, ex.Message, DateTime.UtcNow, DateTime.UtcNow);
      return new ContractRepairResult(violated, 0, 0m);
    }
    var repairMessages = messages.ToList();
    repairMessages.Add(new ChatMessage(ChatRole.Assistant, stepOutput));
    repairMessages.Add(new ChatMessage(ChatRole.User, repairPrompt));

    AgentExecutionResult repairResult;
    try
    {
      repairResult = await _backendResolver.ExecuteAsync(
        new AgentExecutionRequest(
          context.Agent,
          context.Activity,
          context.ActivityContext,
          context.Projects,
          context.Workflow,
          context.Step,
          new ComposedPromptContext(string.Empty, repairMessages, 0),
          context.LlmConfig,
          workspace,
          ownerId,
          context.Execution.Id,
          allowedTools,
          allowedServers,
          context.Execution.ActivityId,
          context.Execution.ExecutionRouteMode,
          RemainingBudgetUsd: RemainingBudget(context),
          ProjectId: context.Execution.ProjectId,
          LlmProviderOverrideId: context.Execution.LlmProviderOverrideId is Guid provider ? new Domain.ValueObjects.AiProviderId(provider) : null),
        ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      context.Execution.AddActionResult(
        "graph.step.contract.repair", context.Agent.Name, "Failed",
        null, ex.Message, DateTime.UtcNow, DateTime.UtcNow);
      return new ContractRepairResult(violated, 0, 0m);
    }

    if (!repairResult.Success)
    {
      context.Execution.AddActionResult(
        "graph.step.contract.repair", context.Agent.Name, "Failed",
        repairResult.StandardOutput ?? repairResult.Output, repairResult.Error,
        DateTime.UtcNow, DateTime.UtcNow);
      return new ContractRepairResult(violated,
        repairResult.Usage is null ? 0 : LlmUsageEstimator.TokensOf(repairResult.Usage, "", ""),
        LlmUsageEstimator.CostOf(repairResult.Usage), repairResult.Usage is null, repairResult.Usage, repairResult.UsageSource);
    }

    var repairOutput = Shared.Text.TerminalText.Strip(repairResult.Output);
    var repaired = StepFieldsParser.MergeRepair(violated, StepFieldsParser.ParsePatch(repairOutput, context.Agent.Fields), context.Agent.Fields);
    var tokens = LlmUsageEstimator.TokensOf(repairResult.Usage, repairPrompt, repairOutput);
    var cost = LlmUsageEstimator.CostOf(repairResult.Usage);
    var estimated = repairResult.Usage is null;

    context.Execution.AddActionResult(
      "graph.step.contract.repair",
      context.Agent.Name,
      repaired.HasViolations ? "Failed" : "Success",
      repairOutput + "\nReparo de formato; esta acao nao comprova implementacao ou aprovacao da entrega."
        + (repaired.Warnings is { Count: > 0 } ? "\n" + string.Join("\n", repaired.Warnings) : ""),
      repaired.HasViolations ? string.Join("\n", repaired.Violations) : null,
      DateTime.UtcNow,
      DateTime.UtcNow);

    return repaired.HasViolations
      ? new ContractRepairResult(repaired, tokens, cost, estimated, repairResult.Usage, repairResult.UsageSource)
      : new ContractRepairResult(repaired, tokens, cost, estimated, repairResult.Usage, repairResult.UsageSource);
  }

  /// <summary>
  /// Pedido do turno de reparo: so o bloco, com a violacao nomeada.
  ///
  /// <para>Nao repete a lista de campos — ela ja veio no prompt do turno anterior, que a
  /// conversa retomada ainda tem. Repetir aqui recria a disputa por atencao que causou a
  /// falha.</para>
  /// </summary>
  private async Task<string> BuildContractRepairPromptAsync(StepFieldsParseResult violated, IReadOnlyCollection<Domain.Aggregates.Agent.AgentFieldSpec> fields, CancellationToken ct)
  {
    var template = _promptTemplates is null ? null : await _promptTemplates.GetByNameAsync(Domain.Catalogs.AgentPromptTemplateNames.CliContractRepair, ct);
    if (template is not { IsActive: true } || string.IsNullOrWhiteSpace(template.Content))
      throw new StepContractException("Template de reparo de contrato ausente/inativo no Portal. Nenhuma segunda chamada foi iniciada.");
    return template.Content.Replace("{{ContractViolations}}", string.Join("\n", violated.Violations.Select(v => "- " + v)), StringComparison.Ordinal)
      .Replace("{{ContractFields}}", System.Text.Json.JsonSerializer.Serialize(StepFieldsParser.InvalidFields(violated, fields)), StringComparison.Ordinal);
  }

  private async Task<IReadOnlyList<MCPToolResult>> ExecuteMcpToolCallsAsync(
    WorkflowStepExecutionContext context,
    IReadOnlyList<MCPToolCallRequest> toolCalls,
    int iteration,
    IReadOnlyCollection<string> allowedTools,
    IReadOnlyCollection<string> allowedServers,
    CancellationToken ct)
  {
    var results = new List<MCPToolResult>();

    foreach (var toolCall in toolCalls)
    {
      var result = await _mcpClient.InvokeToolAsync(
        toolCall.ToolName,
        toolCall.Parameters,
        ct,
        new MCPInvocationContext(
          UserId: context.User?.Id,
          ExecutionId: context.Execution.Id,
          AgentName: context.Agent.Name,
          StepOrder: context.Step.Order,
          InvocationSource: "workflow-step",
          AllowWrite: context.Execution.Workspace is not null,
          Iteration: iteration,
          AllowedTools: allowedTools,
          AllowedServers: allowedServers));

      context.Execution.AddActionResult(
        $"mcp.{result.AccessMode}",
        $"{result.ServerName ?? "unknown"}/{result.ToolName ?? toolCall.ToolName}",
        result.Success ? "Success" : "Failed",
        McpTraceFormatter.BuildTraceOutput(result),
        result.Error,
        result.StartedAt ?? DateTime.UtcNow,
        result.CompletedAt ?? DateTime.UtcNow);

      if (!result.Success)
        throw new DomainException(result.Error ?? $"MCP tool '{toolCall.ToolName}' failed.");

      results.Add(result);
    }

    return results;
  }
}

/// <summary>Resultado do turno de reparo: os campos que valem e o que o turno custou.
/// Campos ficam sendo os VIOLADOS quando o reparo nao resolve — quem decide o que fazer
/// com violacao remanescente e o <c>MafStepExecutor</c>, nao este servico.</summary>
internal readonly record struct ContractRepairResult(
  StepFieldsParseResult Fields,
  int TokensUsed,
  decimal CostUsd,
  bool Estimated = false,
  Application.Models.Cli.CliUsage? Usage = null,
  string? Source = null);
