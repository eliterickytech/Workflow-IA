namespace PeopleBudget.Orchestrator.Domain.SeedWork;

public abstract class Entity<TId> where TId : notnull
{
  public TId Id { get; protected set; } = default!;

  public override bool Equals(object? obj)
  {
    if (obj is not Entity<TId> other) return false;
    return EqualityComparer<TId>.Default.Equals(Id, other.Id);
  }

  public override int GetHashCode() => Id.GetHashCode();
}
