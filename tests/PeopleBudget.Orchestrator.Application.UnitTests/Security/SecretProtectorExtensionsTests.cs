using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
namespace PeopleBudget.Orchestrator.Application.UnitTests.Security;

// UnprotectOrRaw tolera o legado: segredos gravados em claro (pre-cifra) nao
// decifram e voltam como estao; nulos/brancos passam direto sem tocar o protector.
public class SecretProtectorExtensionsTests
{
  private readonly ISecretProtector _protector = Substitute.For<ISecretProtector>();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void UnprotectOrRaw_BlankValue_PassesThroughWithoutProtector(string? value)
  {
    var result = _protector.UnprotectOrRaw(value);

    Assert.Equal(value, result);
    _protector.DidNotReceive().Unprotect(Arg.Any<string>());
  }

  [Fact]
  public void UnprotectOrRaw_ProtectedValue_ReturnsPlaintext()
  {
    _protector.Unprotect("enc:abc").Returns("abc");

    Assert.Equal("abc", _protector.UnprotectOrRaw("enc:abc"));
  }

  [Fact]
  public void UnprotectOrRaw_LegacyPlaintext_FallsBackToRawValue()
  {
    _protector.Unprotect(Arg.Any<string>()).Returns(_ => throw new FormatException("nao e payload protegido"));

    Assert.Equal("token-legado", _protector.UnprotectOrRaw("token-legado"));
  }
}
