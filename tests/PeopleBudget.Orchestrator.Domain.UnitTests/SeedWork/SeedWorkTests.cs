using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.SeedWork;

public class SeedWorkTests
{
  private sealed class FakeEntity : Entity<Guid>
  {
    public FakeEntity(Guid id) => Id = id;
  }

  private sealed record FakeEvent(int N) : IDomainEvent
  {
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
  }

  private sealed class FakeAggregate : AggregateRoot<Guid>
  {
    public FakeAggregate(Guid id) => Id = id;
    public void Raise(int n) => AddDomainEvent(new FakeEvent(n));
  }

  [Fact]
  public void Entity_Equals_ByIdentity()
  {
    var id = Guid.NewGuid();

    Assert.True(new FakeEntity(id).Equals(new FakeEntity(id)));
  }

  [Fact]
  public void Entity_NotEquals_WhenDifferentId()
  {
    Assert.False(new FakeEntity(Guid.NewGuid()).Equals(new FakeEntity(Guid.NewGuid())));
  }

  [Fact]
  public void Entity_NotEquals_WhenComparedToOtherType()
  {
    Assert.False(new FakeEntity(Guid.NewGuid()).Equals("some string"));
  }

  [Fact]
  public void Entity_GetHashCode_MatchesIdHashCode()
  {
    var id = Guid.NewGuid();

    Assert.Equal(id.GetHashCode(), new FakeEntity(id).GetHashCode());
  }

  [Fact]
  public void Aggregate_StartsWithoutEvents()
  {
    Assert.Empty(new FakeAggregate(Guid.NewGuid()).DomainEvents);
  }

  [Fact]
  public void Aggregate_AccumulatesRaisedEvents()
  {
    var sut = new FakeAggregate(Guid.NewGuid());

    sut.Raise(1);
    sut.Raise(2);

    Assert.Equal(2, sut.DomainEvents.Count);
  }

  [Fact]
  public void Aggregate_ClearDomainEvents_EmptiesCollection()
  {
    var sut = new FakeAggregate(Guid.NewGuid());
    sut.Raise(1);

    sut.ClearDomainEvents();

    Assert.Empty(sut.DomainEvents);
  }
}
