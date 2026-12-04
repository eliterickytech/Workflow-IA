using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Reflection;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Maf;

/// <summary>
/// No do grafo MAF: executa UM step do workflow com paridade total com o
/// executor legado — gate de aprovacao (pausa), retries (MaxRetries),
/// tracking por step (AddStepResult + lifecycle + persistencia) e roteamento
/// por sucesso/falha via StepTransition nas arestas condicionais.
///
/// Terminais: falha sem ramo de failure, pausa por aprovacao e estouro da
/// guarda de iteracoes viram WorkflowHalt (YieldOutputAsync) e o no NAO
/// propaga mensagem — o run drena e o host decide o desfecho.
/// </summary>
public sealed class MafStepExecutor : ReflectingExecutor<MafStepExecutor>, IMessageHandler<StepTransition, object?>
{
  private readonly MafStepRunScope _scope;
  private readonly WorkflowStepAggregate _step;
  private readonly bool _hasFailureTarget;
  private readonly bool _hasSuccessTarget;
  private readonly Func<StepTransition, bool>? _anyConditionalRouteMatches;

  public MafStepExecutor(
    MafStepRunScope scope,
    WorkflowStepAggregate step,
    bool hasSuccessTarget,
    bool hasFailureTarget,
    Func<StepTransition, bool>? anyConditionalRouteMatches = null)
    : base($"step-{step.Id.Value:N}")
  {
    _scope = scope;
    _step = step;
    _hasSuccessTarget = hasSuccessTarget;
    _hasFailureTarget = hasFailureTarget;
    _anyConditionalRouteMatches = anyConditionalRouteMatches;
  }

  public async ValueTask<object?> HandleAsync(
    StepTransition message, IWorkflowContext context, CancellationToken cancellationToken)
  {
    using var linked = CancellationTokenSource.CreateLinkedTokenSource(
      _scope.CancellationToken, cancellationToken);
    var ct = linked.Token;
    ct.ThrowIfCancellationRequested();

    if (!_scope.TryEnterIteration())
    {
      _scope.Logger.LogError(
        "Grafo MAF atingiu o limite de iteracoes ({Max}). Encerrando.", MafStepRunScope.MaxGraphIterations);
      await context.YieldOutputAsync(new WorkflowHalt(
        true,
        $"Max graph iterations ({MafStepRunScope.MaxGraphIterations}) exceeded.",
        false,
        message));
      return null;
    }

    var execution = _scope.Execution;

    var edgeTraversals = await _scope.GuardStateAsync(
      () => execution.RegisterEdgeTraversal(message.FromStepId, _step.Id.Value), ct);
    if (edgeTraversals > 1)
    {
      _scope.Logger.LogInformation(
        "Step {StepOrder} alcancado pela {Count}a vez pela mesma aresta (origem {FromStepId}).",
        _step.Order,
        edgeTraversals,
        message.FromStepId);
    }

    if (!execution.HumanHandoffsRequired && _step.RequiresApproval && _scope.Workflow.RequiresApproval && !execution.ApprovalBypassed)
    {
      await _scope.GuardStateAsync(async () =>
      {
        execution.AwaitApproval(
          $"Step {_step.Order} requires approval before continuing.",
          _step.Order);
        await _scope.ExecutionRepository.UpdateAsync(execution, ct);
      }, ct);
      await RequestApprovalGateAsync(execution, $"Step {_step.Order} aguarda aprovacao para continuar.", ct);
      await context.YieldOutputAsync(new WorkflowHalt(false, null, AwaitingApproval: true, message));
      return null;
    }

    if (execution.ApprovalBypassed)
      execution.ConsumeApprovalBypass();

    if (_step.StepType == EStepType.Join)
      return await JoinAsync(execution, message, context, ct);

    if (_step.StepType == EStepType.ConditionalRoute)
      return await RouteOnlyAsync(execution, message, context, ct);

    var agent = await _scope.LoadAgent(_step.AgentId, ct);
    agent.ScopeToProject(execution.ProjectId);
    var providerOverride = _scope.Execution.LlmProviderOverrideId is Guid overrideId
      ? new AiProviderId(overrideId)
      : (AiProviderId?)null;
    var llmConfig = await _scope.LlmKeyResolver.ResolveAsync(agent, _scope.User, providerOverride, ct);
    Exception? lastError = null;
    string? contractReinforcement = null;

    for (var attempt = 0; attempt <= _step.MaxRetries; attempt++)
    {
      var stepStartedAt = DateTime.UtcNow;
      using var progress = Application.Services.ExecutionProgressScope.Begin(
        _scope.ProgressStore, execution.Id, _step.Order, agent.Name, _scope.Logger);
      var progressStatus = "Failed";

      try
      {
        await RegisterStepRunStartAsync(execution, agent.Name, stepStartedAt, ct);

        WorkflowStepExecutionResult stepResult;
        progress?.SetPhase("WaitingForSlot");
        using (await _scope.AcquireCliSlotAsync(ct))
        {
          progress?.SetPhase("PreparingWorkspace");
          stepResult = await _scope.StepRuntimeService.ExecuteAsync(
            new WorkflowStepExecutionContext(
              execution,
              agent,
              _scope.Workflow,
              _step,
              _scope.Activity,
              _scope.ActivityContext,
              _scope.Projects,
              message.Output,
              llmConfig,
              _scope.User,
              contractReinforcement,
              message.Feedback,
              (progress, token) => RegisterGroupChatTurnStartAsync(execution, progress, token),
              (progress, token) => RegisterGroupChatTurnEndAsync(execution, progress, token),
              ResolvePreviousStepArtifactPath(execution, message),
              (workspace, token) => _scope.GuardStateAsync(async () =>
              {
                var run = execution.StepRuns.LastOrDefault(r => r.StepOrder == _step.Order && r.AgentName == agent.Name && r.EndedAt is null);
                if (run is not null && workspace.SubProjectId is not null)
                {
                  execution.SetStepRunSubProject(run.Id, workspace.SubProjectId, workspace.SubProjectName);
                  await _scope.ExecutionRepository.UpdateAsync(execution, token);
                }
              }, token)),
            ct);
        }

        if (stepResult.AcceptanceScopeApproval is { } acceptanceScope)
        {
          await _scope.GuardStateAsync(async () =>
          {
            execution.AddStepResult(agent.Id, agent.Name, _step.Order, stepResult.TokensUsed, stepResult.CostUsd, stepResult.Output);
            execution.AttributeStepRunUsage(agent.Name, _step.Order, null, stepResult.TokensUsed, stepResult.CostUsd,
              stepResult.Turns, stepResult.ApiDurationMs, stepResult.CostReported, stepResult.Usage);
            execution.EndStepRun(agent.Id.Value, agent.Name, _step.Order, DateTime.UtcNow,
              (int)Math.Max(0, (DateTime.UtcNow - stepStartedAt).TotalSeconds), "Plano pronto; aguardando aprovacao humana dos CAs apos o item 2.");
            await _scope.LifecycleService.PersistAsync(execution, ct);
          }, ct);
          progressStatus = "Finished";
          return await PauseForHumanHandoffAsync(execution, context, agent.Name, stepResult.Output,
            EStepVerdict.None, null, null, ct, acceptanceScope);
        }

        var parsedFields = stepResult.Fields ?? StepFieldsParseResult.Empty;
        if (agent.Name is "ProductOwnerFinal" or "CodeReviewer" && StepVerdictReader.Read(parsedFields.Fields) == EStepVerdict.None)
          parsedFields = new StepFieldsParseResult(parsedFields.Fields, parsedFields.Violations.Append("Veredito de revisao ausente ou desconhecido; nao ha decisao valida para avancar.").ToArray());
        progress?.SetPhase("SavingResult");

        if (parsedFields.HasViolations)
        {
          await _scope.GuardStateAsync(async () =>
          {
            execution.AddActionResult("graph.step.contract", $"{agent.Name}:{_step.Order}", "Failed", null,
              string.Join("\n", parsedFields.Violations), stepStartedAt, DateTime.UtcNow);
            execution.RecordFailedStepUsage(agent.Id.Value, agent.Name, _step.Order, stepResult.Output,
              stepResult.TokensUsed, stepResult.CostUsd, stepResult.CostReported, stepResult.Usage,
              stepResult.Turns, stepResult.ApiDurationMs);
            _scope.LifecycleService.SaveStepOutputArtifact(execution, _step, stepResult.Output, _scope.Activity);
            await _scope.ExecutionRepository.UpdateAsync(execution, ct);
          }, ct);
          if (execution.HumanHandoffsRequired)
            return await PauseForHumanHandoffAsync(execution, context, agent.Name, stepResult.Output,
              EStepVerdict.Blocked, parsedFields.Fields, string.Join("; ", parsedFields.Violations), ct);
          throw new Domain.Exceptions.StepContractException("Contrato invalido apos o reparo de formato. A implementacao nao sera repetida automaticamente: " + string.Join("; ", parsedFields.Violations));
        }

        var emittedFields = parsedFields.Fields.Count > 0 ? parsedFields.Fields : null;
        var verdict = StepVerdictReader.Read(emittedFields);

        await _scope.GuardStateAsync(async () =>
        {
          if (parsedFields.HasViolations)
            execution.AddActionResult(
              "graph.step.contract",
              $"{agent.Name}:{_step.Order}",
              "Failed",
              string.Join("\n", parsedFields.Violations),
              null,
              DateTime.UtcNow,
              DateTime.UtcNow);

          execution.AddStepResult(
            agent.Id,
            agent.Name,
            _step.Order,
            stepResult.TokensUsed,
            stepResult.CostUsd,
            stepResult.Output,
            verdict: verdict,
            fields: emittedFields,
            feedback: message.Feedback,
            turns: stepResult.Turns,
            apiDurationMs: stepResult.ApiDurationMs);

          execution.AttributeStepRunUsage(
            agent.Name,
            _step.Order,
            turnIndex: null,
            stepResult.TokensUsed,
            stepResult.CostUsd,
            stepResult.Turns,
            stepResult.ApiDurationMs,
            stepResult.CostReported,
            stepResult.Usage);

          execution.EndStepRun(
            agent.Id.Value,
            agent.Name,
            _step.Order,
            endedAt: DateTime.UtcNow,
            durationSeconds: (int)Math.Max(0, (DateTime.UtcNow - stepStartedAt).TotalSeconds),
            outputSummary: UserSummaryParser.Parse(stepResult.Output) ?? stepResult.Output);

          if (execution.HumanHandoffsRequired || verdict is not (EStepVerdict.Blocked or EStepVerdict.Adjust))
          {
            await _scope.LifecycleService.ValidateStageChecklistAsync(execution, _step.Order, ct);
            if (agent.Name is "ExpertDeveloper" or "FrontendSpecialist")
              await _scope.LifecycleService.ValidateImplementationAsync(execution, agent.Name, _step.Order,
                stepResult.Workspace ?? execution.Workspace, emittedFields, ct, stepResult.Output, stepResult.RepositoryEditedDirectly);
            else if (!stepResult.RepositoryEditedDirectly)
              await _scope.LifecycleService.ApplyImplementationAsync(execution, stepResult.Output, ct);
          }
          _scope.LifecycleService.SaveStepOutputArtifact(execution, _step, stepResult.Output, _scope.Activity);
          await _scope.ExecutionRepository.UpdateAsync(execution, ct);
        }, ct);

        await ApplyDeclaredImpactAsync(execution, emittedFields, ct);
        progressStatus = "Finished";

        if (execution.HumanHandoffsRequired)
          return await PauseForHumanHandoffAsync(execution, context, agent.Name, stepResult.Output,
            verdict, emittedFields, null, ct);

        if (verdict == EStepVerdict.Blocked)
          return await EscalateAsync(
            execution, context, message,
            $"Step {_step.Order} retornou BLOQUEADO: {stepResult.Output}", ct);

        if (verdict == EStepVerdict.Adjust && !_step.Routes.Any(r => !r.IsDefault && r.Matches(emittedFields, verdict)))
          return await EscalateAsync(execution, context, message,
            $"Step {_step.Order} retornou AJUSTAR sem rota de ajuste configurada. {stepResult.Output}", ct);

        if (verdict == EStepVerdict.Adjust && ReturnRouteExceededMaxIterations(execution, out var exceededRoute))
          return await EscalateAsync(
            execution, context, message,
            $"Loop de qualidade no step {_step.Order} excedeu {exceededRoute!.EffectiveMaxIterations} iteracoes. Ultimo feedback: {stepResult.Output}",
            ct);

        if (_hasSuccessTarget)
          await context.SendMessageAsync(new StepTransition(
            true,
            stepResult.Output,
            Verdict: verdict,
            Fields: emittedFields,
            Feedback: verdict == EStepVerdict.Adjust ? stepResult.Output : null,
            FromStepId: _step.Id.Value,
            ConvergenceCount: OutgoingConvergence(emittedFields, verdict, message)));

        return null;
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        lastError = ex;
        await _scope.GuardStateAsync(async () =>
        {
          execution.AddActionResult(
            "graph.step.failure",
            $"{agent.Name}:{_step.Order}",
            "Failed",
            null,
            ex.Message,
            DateTime.UtcNow,
            DateTime.UtcNow);

          await _scope.ExecutionRepository.UpdateAsync(execution, ct);
        }, ct);

        if (execution.HumanHandoffsRequired)
        {
          var failedRun = execution.StepRuns.LastOrDefault(r => r.StepOrder == _step.Order && r.TurnIndex is null);
          if (failedRun?.EndedAt is null)
            failedRun = execution.EndStepRun(agent.Id.Value, agent.Name, _step.Order, DateTime.UtcNow,
              (int)Math.Max(0, (DateTime.UtcNow - stepStartedAt).TotalSeconds), ex.Message);
          if (failedRun is not null) failedRun.Failed = true;
          return await PauseForHumanHandoffAsync(execution, context, agent.Name,
            execution.Steps.LastOrDefault(s => s.StepOrder == _step.Order)?.Output ?? ex.Message,
            EStepVerdict.Blocked, null, ex.Message, ct);
        }

        if (ex is Domain.Exceptions.StepDeliveryException)
          return await EscalateAsync(execution, context, message, ex.Message, ct);
        if (ex is Domain.Exceptions.StepContractException) break;

        if (ex is Domain.Exceptions.StepTimeoutException)
        {
          _scope.Logger.LogError(
            ex,
            "Step {StepOrder} do grafo MAF estourou o tempo na tentativa {Attempt}/{MaxRetries}. NAO vou repetir: "
            + "o prompt e o ambiente seriam os mesmos e o custo seria o timeout inteiro de novo.",
            _step.Order,
            attempt + 1,
            _step.MaxRetries + 1);
          break;
        }

        if (ex is Domain.Exceptions.StepTurnLimitException)
        {
          _scope.Logger.LogError(
            ex,
            "Step {StepOrder} do grafo MAF passou do teto de voltas na tentativa {Attempt}/{MaxRetries}. NAO vou "
            + "repetir: com o mesmo prompt e o mesmo ambiente, a nova tentativa pagaria as mesmas voltas.",
            _step.Order,
            attempt + 1,
            _step.MaxRetries + 1);
          break;
        }

        if (attempt < _step.MaxRetries)
        {
          _scope.Logger.LogWarning(
            ex,
            "Step {StepOrder} do grafo MAF: tentativa {Attempt}/{MaxRetries} falhou. Repetindo...",
            _step.Order,
            attempt + 1,
            _step.MaxRetries + 1);
        }
      }
      finally
      {
        if (progress is not null)
          await progress.CompleteAsync(ct.IsCancellationRequested ? "Cancelled" : progressStatus);
      }
    }

    if (lastError is Domain.Exceptions.StepContractException)
      await _scope.GuardStateAsync(async () =>
      {
        execution.RecordFinalDecision(EStepVerdict.Blocked);
        await _scope.ExecutionRepository.UpdateAsync(execution, ct);
      }, ct);

    var failureReason = lastError?.Message ?? $"Graph step {_step.Order} failed without failure branch.";

    if (_hasFailureTarget && lastError is not Domain.Exceptions.StepContractException)
    {
      await context.SendMessageAsync(new StepTransition(
        false,
        message.Output,
        Feedback: failureReason,
        FromStepId: _step.Id.Value));
      return null;
    }

    await context.YieldOutputAsync(new WorkflowHalt(true, failureReason, false, message));
    return null;
  }

  /// <summary>
  /// Step de condicao: no PURO de decisao. Nao carrega agente, nao resolve
  /// provider e nao chama o runtime service — apenas repassa o envelope, para
  /// que as arestas de rota compiladas decidam o caminho. Custo zero de CLI.
  ///
  /// Ainda assim registra o step (0 tokens, 0 custo), porque a timeline precisa
  /// mostrar que a decisao aconteceu e com quais campos — mas registra como
  /// <see cref="EStepExecutionKind.RoutingDecision"/> e SEM saida propria: herdar
  /// a saida do step anterior fazia um no que nao executou nada parecer trabalho
  /// entregue (RIC-227).
  ///
  /// Sem destino a alcancar, a decisao nao tem para onde ir: encerrar em silencio
  /// deixaria o fluxo morrer no meio com cara de sucesso, entao falha alto.
  /// </summary>
  private async ValueTask<object?> RouteOnlyAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    StepTransition message,
    IWorkflowContext context,
    CancellationToken ct)
  {
    var outgoing = message with
    {
      FromStepId = _step.Id.Value,
      ConvergenceCount = OutgoingConvergence(message.Fields, message.Verdict, message)
    };

    if (!_hasSuccessTarget)
    {
      var reason =
        $"Step {_step.Order} e no de decisao e nao tem nenhuma aresta de saida: nao ha para onde seguir "
        + $"({DescribeTransition(message)}). Cadastre a rota de saida deste step no workflow.";

      _scope.Logger.LogError("Step {StepOrder}: {Reason}", _step.Order, reason);
      await RegisterDecisionAsync(execution, message, reason, ct);
      await context.YieldOutputAsync(new WorkflowHalt(true, reason, false, message));
      return null;
    }

    var fellBackToDefault = _anyConditionalRouteMatches is not null && !_anyConditionalRouteMatches(outgoing);

    var decision = fellBackToDefault
      ? $"Decisao do step {_step.Order}: NENHUMA rota condicional casou ({DescribeTransition(message)}); "
        + "o fluxo seguiu pelo caminho padrao."
      : $"Decisao do step {_step.Order}: rota escolhida por condicao ({DescribeTransition(message)}).";

    if (fellBackToDefault)
    {
      _scope.Logger.LogWarning(
        "Step {StepOrder}: nenhuma rota condicional casou; seguindo pelo caminho padrao. {Transition}",
        _step.Order,
        DescribeTransition(message));
    }
    else
    {
      _scope.Logger.LogInformation(
        "Step {StepOrder} e no de decisao: roteando sem executar agente.", _step.Order);
    }

    await RegisterDecisionAsync(execution, message, decision, ct);
    await context.SendMessageAsync(outgoing);

    return null;
  }

  /// <summary>
  /// Nome do campo em que o Arquiteto declara os repositorios impactados. Fica aqui, e nao
  /// no cadastro do agente, porque o RUNTIME precisa saber qual campo ler para redirecionar
  /// as etapas seguintes — o contrato do agente diz o que emitir, este nome diz o que o
  /// motor obedece.
  /// </summary>
  private const string ImpactedSubProjectsField = "subprojetos";

  /// <summary>
  /// Aplica o impacto que o agente declarou (RIC-227): quem decide em quais repositorios a
  /// atividade mexe e o AGENTE ARQUITETO, durante o fluxo — a atividade normalmente nasce sem
  /// essa informacao.
  ///
  /// Ate aqui a lista de repositorios era fotografada no disparo e nunca mais mudava: mesmo
  /// depois de o Arquiteto dizer "isto e backend, em Library e Management", as etapas
  /// seguintes continuavam sem repositorio e rodavam fora do destino. Agora a declaracao dele
  /// (a) passa a valer para a execucao, (b) faz o workspace ser resolvido de novo, para o
  /// Desenvolvedor cair no repositorio certo, e (c) volta para o cadastro da atividade.
  ///
  /// Falha ao gravar na atividade nao derruba a execucao: o fluxo ja aprendeu os
  /// repositorios, e perder o registro no cadastro e ruido, nao perda de trabalho.
  /// </summary>
  private async Task ApplyDeclaredImpactAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? emittedFields,
    CancellationToken ct)
  {
    if (emittedFields is null
        || !emittedFields.TryGetValue(ImpactedSubProjectsField, out var declared)
        || declared.Count == 0)
      return;

    var applied = await _scope.GuardStateAsync(() => execution.ReplaceProjects(declared), ct);

    _scope.Logger.LogInformation(
      "Step {StepOrder}: impacto declarado pelo agente — a execucao passa a trabalhar em {Projects}.",
      _step.Order,
      string.Join(", ", applied));

    await _scope.LifecycleService.ResolveWorkspaceAsync(
      execution, applied.ToList(), _scope.Activity, _scope.User?.Id, ct);

    if (_scope.ActivityImpactSync is null)
      return;

    try
    {
      var recognized = await _scope.ActivityImpactSync.ApplyAsync(
        execution.ActivityId,
        applied.ToList(),
        _scope.User?.Id.Value ?? Guid.Empty,
        ct);

      if (recognized.Count > 0)
        _scope.Logger.LogInformation(
          "Impacto gravado na atividade: {Recognized}.", string.Join(", ", recognized));
      else
        _scope.Logger.LogWarning(
          "Nenhum dos subprojetos declarados ({Declared}) existe no cadastro do projeto; "
          + "a atividade nao foi atualizada.",
          string.Join(", ", applied));
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _scope.Logger.LogWarning(
        ex, "Nao foi possivel gravar o impacto na atividade; a execucao segue com os repositorios aplicados.");
    }
  }

  /// <summary>
  /// Abre o andamento do step na timeline (RIC-227, Frente 2). O Modelo A gravava so o
  /// RESULTADO (`executionSteps`), enquanto a tela le o ANDAMENTO (`stepRuns`) — que ate
  /// aqui so o harness do Modelo B alimentava. Resultado: etapa concluida no banco e
  /// invisivel na tela, com progresso parado em 0/0.
  ///
  /// A ordem vai normalizada para casar com o plano fotografado; o modo `Maf` distingue,
  /// na propria trilha, o que rodou pelo runtime do que veio reportado pelo harness.
  /// </summary>
  private Task RegisterStepRunStartAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    string agentName,
    DateTime startedAt,
    CancellationToken ct)
    => _scope.GuardStateAsync(async () =>
    {
      execution.StartStepRun(
        _step.AgentId.Value,
        agentName,
        _step.Order,
        startedAt,
        executionMode: "Maf");

      await _scope.LifecycleService.PersistAsync(execution, ct);
    }, ct);

  /// <summary>
  /// Arquivo onde a entrega do passo de ORIGEM ja foi gravada (RIC-227, Frente 14). E a origem
  /// da aresta que importa, nao "o passo de numero anterior": com rota condicional, loop de
  /// qualidade e join, o passo que produziu a saida que estou recebendo so e conhecido pelo
  /// <c>FromStepId</c> da transicao.
  ///
  /// <para>Null quando o passo de origem nao declara artefato ou o arquivo ainda nao existe —
  /// nesse caso o texto anterior segue inteiro no prompt.</para>
  /// </summary>
  private string? ResolvePreviousStepArtifactPath(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    StepTransition message)
  {
    var origin = _scope.Workflow.Steps.FirstOrDefault(step => step.Id.Value == message.FromStepId);

    return origin is null
      ? null
      : Application.Services.StepArtifactPath.ResolveExisting(
          execution.Workspace, origin.OutputArtifactPath, _scope.Activity, origin.AgentName);
  }

  /// <summary>
  /// Abre o turno da mesa redonda na timeline (RIC-227, Frente 2). O turno herda a ordem
  /// INTEIRA da etapa que o contem e se distingue por <c>TurnIndex</c> — o operador passa a
  /// ver "2 de 4" avancando em vez de uma etapa parada por mais de uma hora.
  ///
  /// <para>A ordem carregava um sufixo decimal (2.01, 2.02, ...) para o mesmo efeito. Ordem
  /// de step e inteira; o turno e outra dimensao e viaja em campo proprio.</para>
  /// </summary>
  private Task RegisterGroupChatTurnStartAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    GroupChatTurnProgress progress,
    CancellationToken ct)
    => _scope.GuardStateAsync(async () =>
    {
      execution.StartStepRun(
        _step.AgentId.Value,
        TurnLabel(progress),
        _step.Order,
        DateTime.UtcNow,
        executionMode: "Maf",
        turnIndex: progress.Index);

      await _scope.ExecutionRepository.UpdateAsync(execution, ct);
    }, ct);

  /// <summary>Fecha o turno da mesa redonda com a saida do participante.</summary>
  private Task RegisterGroupChatTurnEndAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    GroupChatTurnProgress progress,
    CancellationToken ct)
    => _scope.GuardStateAsync(async () =>
    {
      execution.AttributeStepRunUsage(
        TurnLabel(progress),
        _step.Order,
        progress.Index,
        progress.TokensUsed,
        progress.CostUsd,
        costReported: progress.CostReported,
        usage: progress.Usage);

      execution.EndStepRun(
        _step.AgentId.Value,
        TurnLabel(progress),
        _step.Order,
        endedAt: DateTime.UtcNow,
        outputSummary: UserSummaryParser.Parse(progress.Output) ?? progress.Output);

      await _scope.ExecutionRepository.UpdateAsync(execution, ct);
    }, ct);

  private static string TurnLabel(GroupChatTurnProgress progress)
    => $"{progress.AgentName} ({progress.Index}/{progress.Total})";

  /// <summary>
  /// Registra o no de decisao na timeline com saida PROPRIA — a descricao da decisao
  /// tomada — em vez da saida do step anterior. Herdar a saida alheia fazia um step
  /// que nao executou nada aparecer como trabalho entregue (RIC-227).
  /// </summary>
  private Task RegisterDecisionAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    StepTransition message,
    string decision,
    CancellationToken ct)
    => _scope.GuardStateAsync(async () =>
    {
      execution.AddStepResult(
        _step.AgentId,
        _step.AgentName,
        _step.Order,
        0,
        0m,
        decision,
        fields: message.Fields,
        feedback: message.Feedback,
        kind: EStepExecutionKind.RoutingDecision);

      WarnWhenAgentWasSkipped(execution, EStepExecutionKind.RoutingDecision);

      await _scope.ExecutionRepository.UpdateAsync(execution, ct);
    }, ct);

  /// <summary>
  /// Criterio de saude do fluxo (RIC-227): um passo com AGENTE cadastrado que termina
  /// sem executar agente nenhum e anomalia, nao caminho normal — foi assim que o passo
  /// de implementacao inteiro foi pulado e a execucao seguiu ate o parecer final.
  ///
  /// O aviso e emitido AQUI, no encerramento do passo, e nao no fim da execucao, para
  /// o operador ver antes de aprovar os gates seguintes. Nao derruba a execucao: no
  /// estrutural sem agente e legitimo, e quem decide seguir e a pessoa.
  /// </summary>
  private void WarnWhenAgentWasSkipped(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    EStepExecutionKind kind)
  {
    if (string.IsNullOrWhiteSpace(_step.AgentName))
      return;

    var target = $"step {_step.Order} - {_step.AgentName}";
    var role = kind == EStepExecutionKind.Convergence ? "convergencia" : "decisao de rota";

    execution.AddHealthWarning(
      "step.agent.not.executed",
      target,
      $"O passo {_step.Order} tem o agente '{_step.AgentName}' cadastrado, mas esta configurado como no de "
      + $"{role}: o agente NAO foi executado e nenhum trabalho foi produzido neste passo. Se ele deveria "
      + "trabalhar (implementacao, revisao, teste), corrija o tipo do passo no workflow antes de seguir.");

    _scope.Logger.LogWarning(
      "Step {StepOrder}: agente '{Agent}' cadastrado mas nao executado (no de {Role}).",
      _step.Order,
      _step.AgentName,
      role);
  }

  /// <summary>Descreve o envelope que chegou ao no de decisao, para o motivo da
  /// falha dizer POR QUE nenhuma rota casou em vez de so afirmar que nao casou.</summary>
  private static string DescribeTransition(StepTransition message)
  {
    var fields = message.Fields is { Count: > 0 }
      ? string.Join("; ", message.Fields.Select(pair => $"{pair.Key}=[{string.Join(", ", pair.Value)}]"))
      : "sem campos emitidos";

    return $"veredito={message.Verdict}, sucesso={message.Success}, {fields}";
  }

  /// <summary>
  /// No de convergencia (fan-in). Nao carrega agente nem chama o runtime service.
  /// Acumula a chegada no aggregate e so segue quando a politica manda: espera
  /// todos os ramos esperados (AllOf) ou segue no primeiro (AnyOf). As chegadas
  /// que nao emitem sao engolidas — e o que faz o step seguinte rodar UMA vez, e
  /// nao uma vez por ramo.
  /// </summary>
  private async ValueTask<object?> JoinAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    StepTransition message,
    IWorkflowContext context,
    CancellationToken ct)
  {
    var expected = message.ConvergenceCount ?? 1;
    var policy = _step.JoinPolicy ?? EJoinPolicy.AllOf;

    var arrival = await _scope.GuardStateAsync(
      () => execution.RegisterJoinArrival(
        _step.Id.Value,
        expected,
        policy,
        message.FromStepId,
        message.Output,
        message.Fields),
      ct);

    if (!arrival.ShouldEmit)
    {
      _scope.Logger.LogInformation(
        "Join {StepOrder}: chegada registrada, aguardando os demais ramos.", _step.Order);
      return null;
    }

    await _scope.GuardStateAsync(async () =>
    {
      execution.AddStepResult(
        _step.AgentId,
        _step.AgentName,
        _step.Order,
        0,
        0m,
        arrival.MergedOutput ?? string.Empty,
        fields: arrival.MergedFields,
        kind: EStepExecutionKind.Convergence);

      WarnWhenAgentWasSkipped(execution, EStepExecutionKind.Convergence);

      await _scope.ExecutionRepository.UpdateAsync(execution, ct);
    }, ct);

    _scope.Logger.LogInformation(
      "Join {StepOrder}: convergencia satisfeita ({Policy}), seguindo.", _step.Order, policy);

    if (_hasSuccessTarget)
      await context.SendMessageAsync(new StepTransition(
        true,
        arrival.MergedOutput,
        Fields: arrival.MergedFields,
        FromStepId: _step.Id.Value));

    return null;
  }

  /// <summary>
  /// Contagem de convergencia a carimbar na saida. Um step que faz fan-out (mais
  /// de uma rota casando) publica quantos ramos abriu; um step que segue para um
  /// unico alvo apenas PROPAGA o que recebeu, para o valor do fork chegar
  /// intacto ao Join la na frente.
  /// </summary>
  private int? OutgoingConvergence(
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields, EStepVerdict verdict, StepTransition incoming)
  {
    var fanOut = _step.Routes.Count(route => !route.IsDefault && route.Matches(fields, verdict));
    return fanOut > 1 ? fanOut : incoming.ConvergenceCount;
  }

  /// <summary>
  /// True quando a rota de retorno por veredito <c>Adjust</c> ja foi percorrida
  /// tantas vezes quanto o seu teto. A contagem por aresta vive no aggregate
  /// (<c>EdgeTraversalCount</c>) e sobrevive a pausa/retomada, entao o teto vale
  /// entre execucoes do mesmo loop.
  /// </summary>
  private bool ReturnRouteExceededMaxIterations(
    Domain.Aggregates.Workflow.WorkflowExecution execution, out WorkflowStepRoute? route)
  {
    route = _step.Routes.FirstOrDefault(r => r.Verdict == EStepVerdict.Adjust && r.EffectiveMaxIterations > 0);
    if (route is null)
      return false;

    return execution.EdgeTraversalCount(_step.Id.Value, route.TargetStepId.Value) >= route.EffectiveMaxIterations;
  }

  /// <summary>
  /// Escala o fluxo para gate humano em vez de falhar, reusando o mecanismo de
  /// aprovacao: o humano decide seguir (aprovar) ou abortar (rejeitar). Usado
  /// pelo veredito BLOQUEADO e pelo estouro do teto de iteracoes — em ambos, N
  /// iteracoes de trabalho ja existem e nao devem ser jogadas fora.
  /// </summary>
  private async ValueTask<object?> EscalateAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    IWorkflowContext context,
    StepTransition message,
    string reason,
    CancellationToken ct)
  {
    await _scope.GuardStateAsync(async () =>
    {
      var decision = StepVerdictReader.Read(execution.Steps.LastOrDefault()?.Fields);
      execution.RecordFinalDecision(decision is EStepVerdict.Adjust or EStepVerdict.Blocked ? decision : EStepVerdict.Blocked);
      execution.AwaitApproval(reason, _step.Order);
      await _scope.ExecutionRepository.UpdateAsync(execution, ct);
    }, ct);

    _scope.Logger.LogInformation(
      "Step {StepOrder}: escalando para gate humano. {Reason}", _step.Order, reason);

    await RequestApprovalGateAsync(execution, reason, ct);
    await context.YieldOutputAsync(new WorkflowHalt(false, null, AwaitingApproval: true, message));
    return null;
  }

  private async ValueTask<object?> PauseForHumanHandoffAsync(WorkflowExecution execution,
    IWorkflowContext context, string agentName, string output, EStepVerdict verdict,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fields, string? findings, CancellationToken ct,
    Application.DTOs.AcceptanceScopeDto? acceptanceScope = null)
  {
    string? gateReason = null;
    await _scope.GuardStateAsync(async () =>
    {
      if (findings is not null) execution.RecordTechnicalAdvisory(_step.Order, findings);
      var run = execution.StepRuns.Last(r => r.StepOrder == _step.Order && r.TurnIndex is null);
      var notices = execution.TechnicalAdvisories.Where(a => a.StepRunId == run.Id).Select(a => a.Message).ToList();
      if (verdict is EStepVerdict.Blocked or EStepVerdict.Adjust)
        notices.Add($"Parecer tecnico: {StepVerdictReader.ExternalName(verdict)}. {output}");
      if (notices.Count > 0 && verdict is not (EStepVerdict.Blocked or EStepVerdict.Adjust)) verdict = EStepVerdict.Adjust;
      var reason = notices.Count == 0 ? "Etapa encerrada. Aguardando aprovacao humana do handoff."
        : "Etapa encerrada com pendencias. Somente o humano decide continuar, ajustar ou rejeitar.\n" + string.Join("\n", notices);
      var next = acceptanceScope is null ? MafWorkflowDefinitionBuilder.HumanHandoffTargets(_scope.Workflow, _step, fields) : new List<int> { _step.Order };
      if (acceptanceScope is not null)
        reason = System.Text.Json.JsonSerializer.Serialize(new { kind = "acceptance-plan", title = "Aprovar plan.md apos o item 2",
          scopeId = acceptanceScope.Id, agentName, criteria = acceptanceScope.Criteria,
          noImpactReason = acceptanceScope.NoImpactReason }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
      gateReason = reason;
      var implementer = _scope.Workflow.Steps.OrderBy(s => s.Order)
        .FirstOrDefault(s => s.Order <= _step.Order && s.AgentName is "ExpertDeveloper" or "FrontendSpecialist");
      execution.AwaitHumanHandoff(new(_step.Order, run.Id, agentName, next,
        Domain.Aggregates.Workflow.StageChecklistPolicy.IsImplementer(agentName) ? _step.Order : implementer?.Order ?? _step.Order,
        output, verdict, reason, fields, acceptanceScope is null ? null : "acceptance-plan"));
      await _scope.LifecycleService.PersistAsync(execution, ct);
    }, ct);
    await RequestApprovalGateAsync(execution, gateReason!, ct, acceptanceScope is not null);
    await context.YieldOutputAsync(new WorkflowHalt(false, null, true,
      new StepTransition(true, output, Verdict: verdict, Fields: fields, FromStepId: _step.Id.Value)));
    return null;
  }

  /// <summary>
  /// Registra o gate de aprovacao da pausa (RIC-209). Antes, a pausa do MAF vivia so
  /// no status da execucao e a tela precisava de um painel proprio, com Aprovar e
  /// Rejeitar apenas; o <c>ExecutionGate</c> — que ja era o mecanismo do modelo
  /// conduzido por CLI — traz os tres verbos (incluindo Ajustar) e a UI que ja
  /// existe. Nome deterministico por step: reentrar no mesmo step nao duplica o gate,
  /// porque o repositorio devolve o gate ativo.
  /// Falha aqui NAO derruba a execucao: a pausa ja esta registrada no aggregate, e
  /// perder o gate significaria perder a decisao, nao o trabalho ja feito.
  /// </summary>
  private async Task RequestApprovalGateAsync(
    Domain.Aggregates.Workflow.WorkflowExecution execution,
    string reason,
    CancellationToken ct, bool acceptancePlan = false)
  {
    var gateName = acceptancePlan ? $"step-{_step.Order}-acceptance-plan" : $"step-{_step.Order}";

    try
    {
      var existing = await _scope.GateRepository.GetActiveAsync(execution.Id, gateName, ct);
      if (existing is not null) return;

      var gate = Domain.Aggregates.Workflow.ExecutionGate.Request(
        execution.Id,
        execution.ActivityId,
        gateName,
        reason,
        requestedBy: "orchestrator",
        stepOrder: _step.Order);

      await _scope.GateRepository.AddAsync(gate, ct);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _scope.Logger.LogWarning(ex,
        "Step {StepOrder}: falha ao registrar o gate de aprovacao; a execucao segue pausada e a decisao pode ser tomada pelo endpoint de aprovacao de step.",
        _step.Order);
    }
  }
}
