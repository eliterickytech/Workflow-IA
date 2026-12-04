using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.ValueObjects;

public record Temperature
{
  public decimal Value { get; }

  public Temperature(decimal value)
  {
    if (value is < 0 or > 2)
      throw new DomainException("Temperature must be between 0 and 2.");
    Value = value;
  }

  public static Temperature Default => new(0.3m);
}
