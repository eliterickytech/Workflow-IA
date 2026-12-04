using PeopleBudget.Orchestrator.Infrastructure.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Auth;

// Cobre o hasher real (PBKDF2 do ASP.NET Identity, apesar do nome legado):
// round-trip Hash/Verify, salt aleatorio, senhas erradas e guardas de vazio.
public class BCryptPasswordHasherTests
{
  private readonly BCryptPasswordHasher _sut = new();

  [Fact]
  public void Hash_ReturnsNonEmptyHashDifferentFromPassword()
  {
    var hash = _sut.Hash("Sup3r!Secret");

    Assert.False(string.IsNullOrEmpty(hash));
    Assert.NotEqual("Sup3r!Secret", hash);
  }

  [Fact]
  public void HashThenVerify_WithSamePassword_ReturnsTrue()
  {
    var hash = _sut.Hash("Sup3r!Secret");

    Assert.True(_sut.Verify("Sup3r!Secret", hash));
  }

  [Fact]
  public void Verify_WithWrongPassword_ReturnsFalse()
  {
    var hash = _sut.Hash("Sup3r!Secret");

    Assert.False(_sut.Verify("outra-senha", hash));
  }

  [Fact]
  public void Hash_TwiceForSamePassword_ProducesDifferentHashesThatBothVerify()
  {
    // PBKDF2 usa salt aleatorio: dois hashes da mesma senha diferem,
    // mas ambos precisam validar.
    var h1 = _sut.Hash("Sup3r!Secret");
    var h2 = _sut.Hash("Sup3r!Secret");

    Assert.NotEqual(h1, h2);
    Assert.True(_sut.Verify("Sup3r!Secret", h1));
    Assert.True(_sut.Verify("Sup3r!Secret", h2));
  }

  [Theory]
  [InlineData("", "hash")]
  [InlineData("senha", "")]
  [InlineData("", "")]
  public void Verify_WithEmptyPasswordOrHash_ReturnsFalse(string password, string hash)
  {
    Assert.False(_sut.Verify(password, hash));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public void Hash_WithEmptyPassword_Throws(string? password)
  {
    Assert.Throws<ArgumentException>(() => _sut.Hash(password!));
  }
}
