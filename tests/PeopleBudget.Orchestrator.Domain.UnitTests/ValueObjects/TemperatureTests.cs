using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

public class TemperatureTests
{
  [Theory]
  [InlineData(0)]
  [InlineData(0.3)]
  [InlineData(2)]
  public void Constructor_WithinRange_KeepsValue(decimal value)
  {
    var sut = new Temperature(value);

    Assert.Equal(value, sut.Value);
  }

  [Theory]
  [InlineData(-0.1)]
  [InlineData(2.1)]
  [InlineData(100)]
  public void Constructor_OutOfRange_ThrowsDomainException(decimal value)
  {
    Assert.Throws<DomainException>(() => new Temperature(value));
  }

  [Fact]
  public void Default_Is_ZeroPointThree()
  {
    Assert.Equal(0.3m, Temperature.Default.Value);
  }
}
