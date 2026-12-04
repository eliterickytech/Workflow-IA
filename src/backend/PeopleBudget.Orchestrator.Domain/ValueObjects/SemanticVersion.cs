namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

public record SemanticVersion(int Major, int Minor, int Patch)
{
  public static SemanticVersion Initial => new(1, 0, 0);

  public SemanticVersion Increment() => new(Major, Minor, Patch + 1);

  public override string ToString() => $"{Major}.{Minor}.{Patch}";
}
