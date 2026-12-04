using PeopleBudget.Orchestrator.Domain.ValueObjects;

// Aliases totalmente qualificados para evitar colisao entre o tipo "Domain" e o
// namespace/assembly PeopleBudget.Orchestrator.Domain.
using DomainAggregate = global::PeopleBudget.Orchestrator.Domain.Aggregates.Domain.Domain;
using DomainUrlEntity = global::PeopleBudget.Orchestrator.Domain.Aggregates.Domain.DomainUrl;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Domain;

public class DomainUrlTests
{
  [Theory]
  [InlineData("  HTTP://Example.COM/  ", "http://example.com")]
  [InlineData("http://a.com", "http://a.com")]
  [InlineData("https://B.com/", "https://b.com")]
  [InlineData("http://c.com///", "http://c.com")]
  [InlineData("/", "/")]
  [InlineData("  /  ", "/")]
  public void Normalize_TrimsLowercasesAndStripsTrailingSlash(string input, string expected)
    => Assert.Equal(expected, DomainUrlEntity.Normalize(input));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  public void Normalize_WithBlank_Throws(string? input)
    => Assert.Throws<ArgumentException>(() => DomainUrlEntity.Normalize(input!));

  [Fact]
  public void DomainUrl_WhenCreatedViaAggregate_ExposesNormalizedUrlActiveAndId()
  {
    var domain = DomainAggregate.Create(ProjectId.CreateNew(), Guid.NewGuid());

    DomainUrlEntity url = domain.AddUrl("  HTTP://Portal.COM/ ");

    Assert.Equal("http://portal.com", url.Url);
    Assert.True(url.IsActive);
    Assert.NotEqual(Guid.Empty, url.Id.Value);
  }
}
