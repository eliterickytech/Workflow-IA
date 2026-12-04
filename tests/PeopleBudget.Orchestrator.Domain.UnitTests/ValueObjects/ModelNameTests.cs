using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.ValueObjects;

public class ModelNameTests
{
  [Theory]
  [InlineData("gpt-4o")]
  [InlineData("claude-opus-4-8")]
  [InlineData("o3-mini")]
  [InlineData("claude-fable-5")]
  public void Constructor_WithKnownModel_KeepsValue(string model)
  {
    var sut = new ModelName(model);

    Assert.Equal(model, sut.Value);
  }

  [Theory]
  [InlineData("gpt-9-super")]   // prefixo gpt- desconhecido, mas aceito
  [InlineData("o1-preview")]
  [InlineData("claude-neo-6")]
  public void Constructor_WithAllowedPrefix_IsAccepted(string model)
  {
    var sut = new ModelName(model);

    Assert.Equal(model, sut.Value);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Constructor_WithEmptyValue_ThrowsDomainException(string? model)
  {
    var ex = Assert.Throws<DomainException>(() => new ModelName(model!));

    Assert.Contains("empty", ex.Message);
  }

  [Theory]
  [InlineData("llama-3")]
  [InlineData("mistral-large")]
  [InlineData("gemini-pro")]
  public void Constructor_WithUnknownPrefix_ThrowsDomainException(string model)
  {
    var ex = Assert.Throws<DomainException>(() => new ModelName(model));

    Assert.Contains("prefixo", ex.Message);
  }

  [Fact]
  public void Records_WithSameValue_AreEqual()
  {
    Assert.Equal(new ModelName("gpt-4o"), new ModelName("gpt-4o"));
  }
}
