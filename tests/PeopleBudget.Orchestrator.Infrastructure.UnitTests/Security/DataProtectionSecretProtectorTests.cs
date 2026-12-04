using Microsoft.AspNetCore.DataProtection;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Infrastructure.Security;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Security;

// Cobre Protect/Unprotect com um provider real de Data Protection em memoria
// (EphemeralDataProtectionProvider), sem dependencia de key ring em disco.
public class DataProtectionSecretProtectorTests
{
  private static ISecretProtector Build()
    => new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

  [Fact]
  public void ProtectThenUnprotect_RoundTripsToOriginal()
  {
    var sut = Build();
    const string plaintext = "ghp_umPatSecretoDeTeste_1234567890";

    var cipher = sut.Protect(plaintext);
    var recovered = sut.Unprotect(cipher);

    Assert.Equal(plaintext, recovered);
  }

  [Fact]
  public void Protect_DoesNotReturnPlaintext()
  {
    var sut = Build();
    const string plaintext = "segredo-em-claro";

    Assert.NotEqual(plaintext, sut.Protect(plaintext));
  }

  [Fact]
  public void Protect_SamePlaintextTwice_ProducesDifferentCiphertexts()
  {
    var sut = Build();
    const string plaintext = "segredo-em-claro";

    // Data Protection inclui material aleatorio: dois protects diferem,
    // mas ambos decifram para o mesmo valor.
    var c1 = sut.Protect(plaintext);
    var c2 = sut.Protect(plaintext);

    Assert.NotEqual(c1, c2);
    Assert.Equal(plaintext, sut.Unprotect(c1));
    Assert.Equal(plaintext, sut.Unprotect(c2));
  }

  [Fact]
  public void ProtectThenUnprotect_EmptyString_RoundTrips()
  {
    var sut = Build();

    Assert.Equal(string.Empty, sut.Unprotect(sut.Protect(string.Empty)));
  }
}
