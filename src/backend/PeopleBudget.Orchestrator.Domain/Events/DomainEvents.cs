using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Events;

public record AgentCreatedEvent(AgentId AgentId) : IDomainEvent
{
  public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record SkillAssignedToAgentEvent(
  AgentId AgentId,
  SkillId SkillId) : IDomainEvent
{
  public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record WorkflowStartedEvent(
  WorkflowId WorkflowId,
  Guid ExecutionId,
  string Activity) : IDomainEvent
{
  public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

public record WorkflowStepCompletedEvent(
  Guid ExecutionId,
  int StepOrder,
  string AgentName,
  int TokensUsed) : IDomainEvent
{
  public DateTime OccurredAt { get; } = DateTime.UtcNow;
}

/// <summary>
/// Execucao encerrada, em qualquer desfecho (concluida, falha, cancelada, rejeitada).
///
/// <para>Carrega <c>ProjectId</c>, <c>OwnerUserId</c> e <c>Activity</c> porque quem reage a
/// um evento de dominio nao deveria precisar voltar ao banco para saber a quem o fato diz
/// respeito — o evento descreve o que aconteceu, inteiro. Sem isso, todo assinante repetiria
/// a mesma consulta por execucao.</para>
/// </summary>
/// <param name="ExecutionId">Identidade da execucao encerrada.</param>
/// <param name="Status">Status final, ja em texto (<c>Completed</c>, <c>Failed</c>, ...).</param>
/// <param name="TotalCostUsd">Custo acumulado da execucao.</param>
/// <param name="ProjectId">Projeto dono da execucao; nulo em execucao sem projeto resolvido.</param>
/// <param name="OwnerUserId">Usuario que disparou a execucao, como texto.</param>
/// <param name="Activity">ISSUE ou rotulo da atividade.</param>
public record WorkflowCompletedEvent(
  Guid ExecutionId,
  string Status,
  decimal TotalCostUsd,
  Guid? ProjectId = null,
  string? OwnerUserId = null,
  string? Activity = null) : IDomainEvent
{
  public DateTime OccurredAt { get; } = DateTime.UtcNow;
}
