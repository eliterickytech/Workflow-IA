namespace PeopleBudget.Orchestrator.Application.Models.MongoReview;

/// <summary>Identidade interna da execucao; nunca preenchida por argumentos da LLM.</summary>
public sealed record MongoReviewActor(Guid ExecutionId, Guid? ProjectId, string? UserId, string AgentName, Guid? SpecialistRunId = null);

public static class MongoReviewActorContext
{
  private static readonly AsyncLocal<MongoReviewActor?> State = new();
  public static MongoReviewActor? Current => State.Value;
  public static IDisposable Enter(MongoReviewActor actor)
  {
    var previous = State.Value;
    State.Value = actor;
    return new Scope(() => State.Value = previous);
  }
  private sealed class Scope(Action restore) : IDisposable
  {
    public void Dispose() => restore();
  }
}
