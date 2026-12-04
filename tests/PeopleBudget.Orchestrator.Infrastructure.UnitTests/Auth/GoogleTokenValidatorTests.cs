using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Infrastructure.Auth;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Auth;

// Cobre os ramos deterministicos (sem rede): token vazio, ClientId ausente e
// token malformado (falha de parse -> InvalidJwtException -> null). O caminho de
// sucesso (assinatura valida + checagem de dominio) depende de um ID token real
// assinado pelo Google e nao e coberto por teste unitario.
public class GoogleTokenValidatorTests
{
  private readonly IConfiguration _config = Substitute.For<IConfiguration>();
  private readonly ILogger<GoogleTokenValidator> _logger = Substitute.For<ILogger<GoogleTokenValidator>>();

  private GoogleTokenValidator Build() => new(_config, _logger);

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Validate_WhenTokenBlank_ReturnsNull(string? token)
  {
    Assert.Null(await Build().ValidateAsync(token!));
  }

  [Fact]
  public async Task Validate_WhenClientIdMissing_ReturnsNull()
  {
    _config["Google:ClientId"].Returns((string?)null);

    Assert.Null(await Build().ValidateAsync("qualquer.token.aqui"));
  }

  [Fact]
  public async Task Validate_WhenTokenMalformed_ReturnsNull()
  {
    // ClientId configurado, mas o token nao e um JWT valido: o parse falha
    // (InvalidJwtException) antes de qualquer chamada de rede -> null.
    _config["Google:ClientId"].Returns("client-id-fake");
    _config["Google:HostedDomain"].Returns((string?)null);

    Assert.Null(await Build().ValidateAsync("nao-e-um-jwt"));
  }
}
