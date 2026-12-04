using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

public class MaxTokensTests
{
  [Theory]
  [InlineData(1)]
  [InlineData(128_000)]
  [InlineData(200_000)]
  public void Constructor_WithinRange_KeepsValue(int value)
  {
    var sut = new MaxTokens(value);

    Assert.Equal(value, sut.Value);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(-5)]
  [InlineData(200_001)]
  public void Constructor_OutOfRange_ThrowsDomainException(int value)
  {
    Assert.Throws<DomainException>(() => new MaxTokens(value));
  }

  [Fact]
  public void Default_Is_128k()
  {
    Assert.Equal(128_000, MaxTokens.Default.Value);
  }
}
