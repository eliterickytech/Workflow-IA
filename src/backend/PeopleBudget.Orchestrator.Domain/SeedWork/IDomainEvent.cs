namespace PeopleBudget.Orchestrator.Domain.SeedWork;

public interface IDomainEvent
{
  DateTime OccurredAt { get; }
}
