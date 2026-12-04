using AiProviderAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider.AiProvider;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.AiProvider;

public class AiProviderTests
{
  [Fact]
  public void Create_SetsPropertiesTrimsNameAndDefaults()
  {
    // A chave de API NAO vive mais no provider (era plaintext); cada usuario
    // guarda a sua cifrada no vinculo. O provider e apenas o catalogo.
    var sut = AiProviderAggregate.Create("  Azure OpenAI  ", "https://api.example", isDefault: true);

    Assert.Equal("Azure OpenAI", sut.Name);
    Assert.Equal("https://api.example", sut.BaseUrl);
    Assert.True(sut.IsDefault);
    Assert.True(sut.IsActive);
    Assert.Empty(sut.Models);
    Assert.NotEqual(Guid.Empty, sut.Id.Value);
    // Campos de apresentacao nascem nulos (preenchidos depois pela UI/seed).
    Assert.Null(sut.DisplayName);
    Assert.Null(sut.Icon);
    Assert.Null(sut.Color);
  }

  [Fact]
  public void Create_WithNullOptionalFields_KeepsNull()
  {
    // BaseUrl e gravado como veio (sem NullIfBlank no Create).
    var sut = AiProviderAggregate.Create("OpenAI", baseUrl: null, isDefault: false);

    Assert.Null(sut.BaseUrl);
    Assert.False(sut.IsDefault);
    Assert.True(sut.IsActive);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Create_HonorsIsDefaultFlag(bool isDefault)
  {
    var sut = AiProviderAggregate.Create("Provider", "url", isDefault);

    Assert.Equal(isDefault, sut.IsDefault);
  }
}
