namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

public record RagProjectScope(bool AllProjects, IReadOnlyList<Guid> ProjectIds, IReadOnlyList<string> Slugs);

public interface IRagProjectScopeResolver
{
  Task<RagProjectScope> ResolveAsync(IReadOnlyCollection<string>? requestedProjects, CancellationToken ct = default);
}
