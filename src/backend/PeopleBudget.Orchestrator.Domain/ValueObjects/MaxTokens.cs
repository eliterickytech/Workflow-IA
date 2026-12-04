using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

public record MaxTokens
{
  public int Value { get; }

  public MaxTokens(int value)
  {
    if (value is < 1 or > 200_000)
      throw new DomainException("MaxTokens must be between 1 and 200000.");
    Value = value;
  }

  public static MaxTokens Default => new(128_000);
}
