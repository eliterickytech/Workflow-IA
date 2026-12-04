using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

/// <summary>Executa um subagente a pedido do agente do passo.</summary>
public interface ISubAgentInvoker
{
  /// <summary>Roda <paramref name="subAgent"/> com a <paramref name="task"/> no mesmo contexto da
  /// execucao de <paramref name="parent"/> e devolve a resposta dele (ou o motivo da falha).</summary>
  Task<string> InvokeAsync(AgentExecutionRequest parent, Agent subAgent, string task, CancellationToken ct = default);
}

/// <summary>
/// Subagente como ferramenta: o agente do passo (ex.: Backend) delega uma tarefa a um agente
/// especialista cadastrado como subagente dele no Portal (ex.: Devops para branch e Pull Request),
/// e recebe a resposta como resultado da tool.
///
/// <para>O subagente roda como um participante da Mesa Redonda: com as PROPRIAS skills, tools e
/// LLM, no mesmo workspace, usuario, execucao e projeto. Ganha conversa propria na CLI (nao
/// retoma a do agente que o chamou) e nao recebe subagentes: um nivel so, para nao haver
/// delegacao em cadeia nem ciclo.</para>
///
/// <para>As dependencias de execucao sao resolvidas na hora: o executor de agentes depende do
/// provedor de tools, que depende deste invocador.</para>
/// </summary>
public sealed class SubAgentInvoker : ISubAgentInvoker
{
  /// <summary>Profundidade maxima: o subagente nao delega de novo.</summary>
  public const int MaxDepth = 1;

  private readonly IServiceProvider _services;
  private readonly ILogger<SubAgentInvoker> _logger;

  public SubAgentInvoker(IServiceProvider services, ILogger<SubAgentInvoker> logger)
  {
    _services = services;
    _logger = logger;
  }

  public async Task<string> InvokeAsync(
    AgentExecutionRequest parent, Agent subAgent, string task, CancellationToken ct = default)
  {
    if (parent.SubAgentDepth >= MaxDepth)
      return $"O subagente {subAgent.Name} nao pode ser chamado daqui: subagente nao delega a outro.";

    if (string.IsNullOrWhiteSpace(task))
      return "Informe a tarefa do subagente em 'tarefa'.";

    var composer = _services.GetRequiredService<IMafAgentComposer>();
    var llmResolver = _services.GetRequiredService<ILlmKeyResolver>();
    var backend = _services.GetRequiredService<IAgentExecutionBackendResolver>();
    var mongoReview = _services.GetService<Application.Interfaces.MongoReview.IMongoReviewService>();
    Guid? reviewRunId = subAgent.Name == "MongoDbSpecialist" && mongoReview is not null && parent.ExecutionId is Guid executionId
      ? await mongoReview.StartSpecialistInvocationAsync(executionId, ct) : null;
    if (reviewRunId is Guid runId)
      task += $"\nMongoReviewRunId: {runId}. Passe esse runId em mongo_review_begin para vincular o parecer a esta chamada real.";
    var specialistSucceeded = false;
    try
    {
      var envelope = _services.GetService<IAgentWorkspaceEnvelope>();

      subAgent.ScopeToProject(parent.ProjectId);

      if (envelope is not null && !string.IsNullOrWhiteSpace(parent.Workspace?.RootPath))
      {
        try
        {
          await envelope.MaterializeAsync(subAgent, parent.Workspace!.RootPath, parent.ProjectId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
          _logger.LogWarning(ex, "Skills do subagente {SubAgent} nao foram materializadas; seguindo sem elas.", subAgent.Name);
        }
      }

      var context = BuildContext(parent, task);
      var composed = await composer.ComposeAsync(
        subAgent,
        parent.Workflow,
        parent.Step,
        parent.Activity,
        context,
        string.Empty,
        parent.Projects.ToList(),
        null,
        parent.Workspace,
        ct,
        executionProjectId: parent.ProjectId);

      var user = parent.UserId is { } owner
        ? await _services.GetRequiredService<IUserRepository>().GetByIdAsync(owner, ct)
        : null;
      var llm = await llmResolver.ResolveAsync(subAgent, user, parent.LlmProviderOverrideId, ct);

      _logger.LogInformation(
        "Agente {Agent} delegou ao subagente {SubAgent} (execucao {Execution}).",
        parent.Agent.Name, subAgent.Name, parent.ExecutionId);

      var result = await backend.ExecuteAsync(
        new AgentExecutionRequest(
          subAgent,
          parent.Activity,
          context,
          parent.Projects,
          parent.Workflow,
          parent.Step,
          new ComposedPromptContext(composed.Instructions, composed.Messages, composed.EstimatedTokens),
          llm,
          parent.Workspace,
          parent.UserId,
          parent.ExecutionId,
          ActivityId: parent.ActivityId,
          RouteModeOverride: parent.RouteModeOverride,
          RemainingBudgetUsd: parent.RemainingBudgetUsd,
          ProjectId: parent.ProjectId,
          SubAgentDepth: parent.SubAgentDepth + 1,
          MongoReviewRunId: reviewRunId,
          LlmProviderOverrideId: parent.LlmProviderOverrideId),
        ct);

      specialistSucceeded = result.Success;
      return result.Success
        ? result.Output
        : $"O subagente {subAgent.Name} falhou: {result.Error}";
    }
    finally
    {
      if (reviewRunId is Guid completedRun && mongoReview is not null && parent.ExecutionId is Guid reviewExecutionId)
        await mongoReview.RecordSpecialistInvocationAsync(reviewExecutionId, completedRun, specialistSucceeded, CancellationToken.None);
    }
  }

  /// <summary>A tarefa vem primeiro; o contexto do passo vai junto para o subagente nao trabalhar
  /// no escuro (ISSUE, projetos, o que o agente que chamou ja sabe).</summary>
  private static string BuildContext(AgentExecutionRequest parent, string task)
    => $"""
      === TAREFA DELEGADA POR {parent.Agent.Name} ===
      {task.Trim()}

      Responda com o resultado da tarefa (o que foi feito, links reais, pendencias). Nao execute
      nada fora da tarefa.

      === CONTEXTO DA ATIVIDADE ===
      {parent.ActivityContext}
      """;
}
