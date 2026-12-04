using MediatR;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Application.Commands.Workflows;

/// <summary>Substitui TODO o grafo (steps + arestas) de um workflow de forma
/// atomica. Metadados (nome/descricao/RAG/checkpoints) vao pelo UpdateWorkflow;
/// aqui e so o grafo. Os ids dos steps vem do cliente (CSUUID), entao as arestas
/// referenciam ids reais no mesmo payload.</summary>
public record SaveWorkflowGraphCommand(string Id, SaveWorkflowGraphRequest Request) : IRequest<WorkflowDto>;

public class SaveWorkflowGraphCommandHandler : IRequestHandler<SaveWorkflowGraphCommand, WorkflowDto>
{
  private readonly IWorkflowRepository _repository;
  private readonly Interfaces.Bootstrap.IBootstrapDocumentService? _bootstrap;

  public SaveWorkflowGraphCommandHandler(
    IWorkflowRepository repository,
    Interfaces.Bootstrap.IBootstrapDocumentService? bootstrap = null)
  {
    _repository = repository;
    _bootstrap = bootstrap;
  }

  public async Task<WorkflowDto> Handle(SaveWorkflowGraphCommand command, CancellationToken ct)
  {
    var workflow = await _repository.GetByIdAsync(new WorkflowId(Guid.Parse(command.Id)), ct)
      ?? throw new WorkflowNotFoundException($"Workflow '{command.Id}' not found.");

    var drafts = command.Request.Steps.Select(ToDraft).ToList();

    workflow.ReplaceGraph(drafts);

    await _repository.UpdateAsync(workflow, ct);
    if (_bootstrap is not null)
      await _bootstrap.RefreshAffectedAsync(workflow.ProjectId, Guid.Empty, ct);
    return workflow.ToDto();
  }

  private static WorkflowStepDraft ToDraft(GraphStepRequest s)
  {
    var stepType = Enum.TryParse<EStepType>(s.StepType, ignoreCase: true, out var parsed)
      ? parsed
      : EStepType.Normal;

    return new WorkflowStepDraft(
      new WorkflowStepId(Guid.Parse(s.Id)),
      new AgentId(Guid.TryParse(s.AgentId, out var agentId) ? agentId : Guid.Empty),
      s.AgentName,
      s.Order,
      stepType,
      s.RequiresApproval,
      s.TimeoutMinutes,
      s.MaxRetries,
      string.IsNullOrWhiteSpace(s.ConditionalField) ? null : s.ConditionalField.Trim(),
      string.IsNullOrWhiteSpace(s.OutputArtifactPath) ? null : s.OutputArtifactPath.Trim(),
      ParseStepId(s.NextStepIdOnSuccess),
      ParseStepId(s.NextStepIdOnFailure),
      ToRoutes(s.Routes),
      ToJoinPolicy(s.JoinPolicy));
  }

  /// <summary>Politica invalida cai em <c>AllOf</c>; o validador ja rejeita
  /// antes. Null fora de step de Join (o aggregate zera a politica nos demais
  /// tipos).</summary>
  private static EJoinPolicy? ToJoinPolicy(string? policy)
    => Enum.TryParse<EJoinPolicy>(policy, ignoreCase: true, out var parsed) ? parsed : null;

  /// <summary>Operador invalido cai em <c>Equals</c> por simetria com o fallback
  /// de <c>StepType</c>; o validador ja rejeita antes de chegar aqui.</summary>
  private static IReadOnlyList<WorkflowStepRoute>? ToRoutes(List<WorkflowStepRouteDto>? routes)
  {
    if (routes is null || routes.Count == 0)
      return null;

    return routes
      .Select(route => new WorkflowStepRoute(
        string.IsNullOrWhiteSpace(route.Field) ? null : route.Field.Trim(),
        Enum.TryParse<EWorkflowRouteOperator>(route.Operator, ignoreCase: true, out var op)
          ? op
          : EWorkflowRouteOperator.Equals,
        string.IsNullOrWhiteSpace(route.Value) ? null : route.Value.Trim(),
        new WorkflowStepId(Guid.Parse(route.TargetStepId)),
        route.IsDefault,
        ToVerdict(route.Verdict),
        route.MaxIterations))
      .ToList();
  }

  /// <summary>Aceita tanto o vocabulario de fronteira (ENTREGUE/AJUSTAR/BLOQUEADO)
  /// quanto o nome do enum. Null quando ausente ou desconhecido — vira rota de
  /// campo comum.</summary>
  private static EStepVerdict? ToVerdict(string? verdict)
  {
    var parsed = StepVerdictReader.Parse(verdict);
    return parsed == EStepVerdict.None ? null : parsed;
  }

  private static WorkflowStepId? ParseStepId(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : new WorkflowStepId(Guid.Parse(value));
}
