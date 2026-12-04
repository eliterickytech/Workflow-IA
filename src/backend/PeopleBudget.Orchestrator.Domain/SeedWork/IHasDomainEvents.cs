namespace PeopleBudget.Orchestrator.Domain.SeedWork;

public interface IHasDomainEvents
{
  IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
  void ClearDomainEvents();
}
