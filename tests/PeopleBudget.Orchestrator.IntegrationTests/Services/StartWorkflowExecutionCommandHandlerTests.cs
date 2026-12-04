using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Workflow;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.IntegrationTests.Services;

public class StartWorkflowExecutionCommandHandlerTests
{
  [Fact]
  public async Task Handle_WhenWorkflowIdIsMissing_UsesChatDevelopmentWorkflow()
  {
    var executor = new CapturingWorkflowExecutor();
    var handler = new StartWorkflowExecutionCommandHandler(executor, new AlwaysUsableReadiness());
    var request = new StartExecutionRequest(
      WorkflowId: null,
      Sprint: "31",
      Activity: "DRHINOVORC-1089",
      Projects: ["management"]);

    var result = await handler.Handle(new StartWorkflowExecutionCommand(request), CancellationToken.None);

    Assert.Equal(StartWorkflowExecutionCommandHandler.ChatDevelopmentWorkflowId, result.WorkflowId);
    Assert.Equal(WorkflowId.FromString(StartWorkflowExecutionCommandHandler.ChatDevelopmentWorkflowId).Value, executor.CapturedWorkflowId);
  }

  /// <summary>Preflight permissivo: o teste cobre a resolucao de workflow, nao
  /// a barreira de prontidao.</summary>
  private sealed class AlwaysUsableReadiness : ILlmProviderReadinessService
  {
    public Task<IReadOnlyList<LlmProviderReadinessDto>> ListAsync(
      Guid? projectId, CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<LlmProviderReadinessDto>>([]);

    public Task<LlmProviderReadinessDto?> GetAsync(
      AiProviderId providerId, CancellationToken ct = default)
      => Task.FromResult<LlmProviderReadinessDto?>(null);

    public Task EnsureUsableAsync(AiProviderId providerId, CancellationToken ct = default, string? routeMode = null)
      => Task.CompletedTask;
  }

  private sealed class CapturingWorkflowExecutor : IWorkflowExecutor
  {
    public Task<WorkflowExecution> RunClaimedAsync(WorkflowExecution execution, CancellationToken ct = default)
      => Task.FromResult(execution);

    public Guid CapturedWorkflowId { get; private set; }

    public Task<WorkflowExecution> ExecuteAsync(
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
      CapturedWorkflowId = workflowId.Value;
      return Task.FromResult(WorkflowExecution.Start(workflowId, sprint, activity, context, projects));
    }

    public Task<WorkflowExecution> ResumeAsync(Guid executionId, CancellationToken ct = default)
      => throw new NotSupportedException();
  }
}
