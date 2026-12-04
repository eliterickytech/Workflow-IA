using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Execution;

public interface IWorkspaceResolver
{
  /// <param name="projectId">
  /// Projeto dono da atividade (RIC-227, Frente 14). Resolve o slug que define onde a ENTREGA
  /// e materializada: <c>data/{slug}/out/{ISSUE}</c>. Sem projeto, a entrega cai no workspace
  /// da execucao — melhor que nao gravar, e o log diz o motivo.
  /// </param>
  Task<ExecutionWorkspaceInfo> ResolveAsync(
    Guid executionId,
    IReadOnlyCollection<string> projects,
    string activity,
    UserId? userId = null,
    CancellationToken ct = default,
    Guid? projectId = null);
}
