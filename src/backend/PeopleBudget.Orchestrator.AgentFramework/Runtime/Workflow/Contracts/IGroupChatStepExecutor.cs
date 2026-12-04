using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;
using WorkflowStepAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.WorkflowStep;
using ExecutionWorkspaceInfoAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.ExecutionWorkspaceInfo;
using PeopleBudget.Orchestrator.Domain.Interfaces.Services;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Contracts;

public interface IGroupChatStepExecutor
{
  Task<GroupChatResult> ExecuteAsync(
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
    AiProviderId? llmProviderOverrideId = null);
}
