using System.Reflection;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.AiProvider;

public class AiModelTests
{
  // AiModel tem construtor e SetDefault internal e nenhuma factory publica no
  // aggregate AiProvider (nao existe AddModel). Sem InternalsVisibleTo para o
  // projeto de teste, a unica forma de exercitar o tipo e via reflexao.
  private static readonly ConstructorInfo Ctor = typeof(AiModel).GetConstructor(
    BindingFlags.Instance | BindingFlags.NonPublic,
    null,
    new Type[]
    {
      typeof(AiModelId),
      typeof(AiProviderId),
      typeof(string),
      typeof(string),
      typeof(IEnumerable<string>),
      typeof(int?),
      typeof(bool),
      typeof(decimal?),
      typeof(decimal?),
      typeof(bool)
    },
    null)!;

  private static AiModel NewModel(
    IEnumerable<string>? capabilities,
    AiProviderId? providerId = null,
    int? maxTokens = 8000,
    bool isDefault = false,
    decimal? inputCost = null,
    decimal? outputCost = null)
    => (AiModel)Ctor.Invoke(new object?[]
    {
      AiModelId.CreateNew(),
      providerId ?? AiProviderId.CreateNew(),
      "gpt-4o",
      "GPT-4o",
      capabilities,
      maxTokens,
      isDefault,
      inputCost,
      outputCost,
      true
    });

  private static void InvokeSetDefault(AiModel model, bool value)
    => typeof(AiModel)
      .GetMethod("SetDefault", BindingFlags.Instance | BindingFlags.NonPublic)!
      .Invoke(model, new object[] { value });

  [Fact]
  public void Ctor_SetsScalarProperties()
  {
    var providerId = AiProviderId.CreateNew();

    var sut = NewModel(capabilities: null, providerId: providerId, maxTokens: 128000, isDefault: true);

    Assert.Equal(providerId, sut.AiProviderId);
    Assert.Equal("gpt-4o", sut.Name);
    Assert.Equal("GPT-4o", sut.DisplayName);
    Assert.Equal(128000, sut.MaxTokens);
    Assert.True(sut.IsDefault);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
  }

  [Fact]
  public void Ctor_FiltersTrimsAndDedupesCapabilities()
  {
    var sut = NewModel(new[] { "chat", " chat ", "CHAT", "  ", "vision", "" });

    // blanks removidos; " chat " trimado; duplicatas (CHAT) removidas OrdinalIgnoreCase.
    Assert.Equal(2, sut.Capabilities.Count);
    Assert.Contains("chat", sut.Capabilities);
    Assert.Contains("vision", sut.Capabilities);
  }

  [Fact]
  public void Ctor_NullCapabilities_YieldsEmptyList()
  {
    var sut = NewModel(capabilities: null);

    Assert.NotNull(sut.Capabilities);
    Assert.Empty(sut.Capabilities);
  }

  [Fact]
  public void Ctor_SetsCosts()
  {
    var sut = NewModel(capabilities: null, inputCost: 3.5m, outputCost: 15m);

    Assert.Equal(3.5m, sut.InputCostPer1MUsd);
    Assert.Equal(15m, sut.OutputCostPer1MUsd);
  }

  [Fact]
  public void Ctor_NullOptionalNumbers_StayNull()
  {
    var sut = NewModel(capabilities: null, maxTokens: null, inputCost: null, outputCost: null);

    Assert.Null(sut.MaxTokens);
    Assert.Null(sut.InputCostPer1MUsd);
    Assert.Null(sut.OutputCostPer1MUsd);
  }

  [Fact]
  public void SetDefault_TogglesFlag()
  {
    var sut = NewModel(capabilities: null, isDefault: false);

    InvokeSetDefault(sut, true);
    Assert.True(sut.IsDefault);

    InvokeSetDefault(sut, false);
    Assert.False(sut.IsDefault);
  }
}
