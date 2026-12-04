using PeopleBudget.Orchestrator.Infrastructure.Email;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Email;

// Cobre a selecao do provedor (ResolveProviderKey): Provider explicito normalizado,
// pass-through de chaves abertas (ex.: futuro "brevo") e o default "smtp" quando vazio.
public class EmailOptionsTests
{
  [Theory]
  [InlineData("smtp", "smtp")]
  [InlineData("  SMTP ", "smtp")]
  [InlineData("brevo", "brevo")]
  [InlineData("Brevo", "brevo")]
  public void ResolveProviderKey_UsesExplicitProvider_Normalized(string provider, string expected)
  {
    var options = new EmailOptions { Provider = provider };

    Assert.Equal(expected, options.ResolveProviderKey());
  }

  [Fact]
  public void ResolveProviderKey_EmptyProvider_DefaultsToSmtp()
  {
    var options = new EmailOptions { Provider = "" };

    Assert.Equal(EmailProviders.Smtp, options.ResolveProviderKey());
  }
}
