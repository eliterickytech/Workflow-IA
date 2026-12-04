using System.Text.Json;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.Audit;

/// <summary>
/// Redacao estrutural (recursiva) de payload JSON da trilha de auditoria e o corte por tamanho
/// com marcador. Segredo nenhum pode chegar ao banco, em qualquer nivel do documento.
/// </summary>
public class AuditJsonRedactorTests
{
  [Fact]
  public void Sanitize_IncompleteJson_DoesNotPersistPartialSecrets()
  {
    const string incomplete = "{\"nested\":{\"password\":\"primeira parte segunda parte";
    var result = AuditPayload.Sanitize(incomplete);
    Assert.DoesNotContain("primeira", result);
    Assert.DoesNotContain("segunda", result);
    Assert.Contains("omitido", result);
  }

  [Theory]
  [InlineData("password")]
  [InlineData("newPassword")]
  [InlineData("pwd")]
  [InlineData("senha")]
  [InlineData("token")]
  [InlineData("accessToken")]
  [InlineData("refresh_token")]
  [InlineData("apiKey")]
  [InlineData("api-key")]
  [InlineData("clientSecret")]
  [InlineData("Authorization")]
  [InlineData("cookie")]
  [InlineData("Set-Cookie")]
  [InlineData("connectionString")]
  [InlineData("ConnectionStrings")]
  [InlineData("pat")]
  [InlineData("devopsPat")]
  public void IsSensitiveKey_ReconheceChavesSensiveis(string key)
    => Assert.True(AuditJsonRedactor.IsSensitiveKey(key));

  [Theory]
  [InlineData("name")]
  [InlineData("path")]
  [InlineData("pattern")]
  [InlineData("hookName")]
  [InlineData("executionId")]
  public void IsSensitiveKey_NaoMarcaChavesComuns(string key)
    => Assert.False(AuditJsonRedactor.IsSensitiveKey(key));

  [Fact]
  public void TryRedact_MascaraSegredoEmQualquerNivel()
  {
    const string json = """
      {
        "name": "ana",
        "password": "s3cr3t",
        "nested": { "apiKey": "sk-123", "deeper": [ { "token": "abc.def" }, { "clientSecret": "xyz" } ] },
        "headers": { "Authorization": "Bearer eyJhbGciOi", "Cookie": "sid=42" }
      }
      """;

    var redacted = AuditJsonRedactor.TryRedact(json);

    Assert.NotNull(redacted);
    foreach (var secret in new[] { "s3cr3t", "sk-123", "abc.def", "xyz", "eyJhbGciOi", "sid=42" })
      Assert.DoesNotContain(secret, redacted);
    using var doc = JsonDocument.Parse(redacted!);
    Assert.Equal("ana", doc.RootElement.GetProperty("name").GetString());
    Assert.Equal(AuditJsonRedactor.Mask, doc.RootElement.GetProperty("password").GetString());
    Assert.Equal(AuditJsonRedactor.Mask,
      doc.RootElement.GetProperty("nested").GetProperty("deeper")[0].GetProperty("token").GetString());
  }

  [Fact]
  public void TryRedact_MantemContagemDeTokensNumerica()
  {
    var redacted = AuditJsonRedactor.TryRedact("""{"inputTokens":120,"maxTokens":4000,"harnessTokenConfigured":true}""");

    using var doc = JsonDocument.Parse(redacted!);
    Assert.Equal(120, doc.RootElement.GetProperty("inputTokens").GetInt32());
    Assert.True(doc.RootElement.GetProperty("harnessTokenConfigured").GetBoolean());
  }

  [Fact]
  public void TryRedact_RedigeConnectionStringEmValorDeTexto()
  {
    var redacted = AuditJsonRedactor.TryRedact(
      """{"description":"mongodb://admin:Sup3rS3nha@db:27017","dsn":"Server=x;Password=p4ss;Database=y"}""");

    Assert.NotNull(redacted);
    Assert.DoesNotContain("Sup3rS3nha", redacted);
    Assert.DoesNotContain("p4ss", redacted);
    Assert.Contains("admin", redacted);
  }

  [Fact]
  public void TryRedact_PreservaAcentos()
  {
    var redacted = AuditJsonRedactor.TryRedact("""{"title":"Ação de configuração"}""");

    Assert.Contains("Ação de configuração", redacted);
  }

  [Theory]
  [InlineData("")]
  [InlineData("not json")]
  [InlineData("{\"truncado\": \"abc")]
  public void TryRedact_TextoQueNaoEJson_DevolveNull(string text)
    => Assert.Null(AuditJsonRedactor.TryRedact(text));

  [Fact]
  public void Sanitize_JsonTruncado_CaiNaRegexESemSegredo()
  {
    var sanitized = AuditPayload.Sanitize("{\"password\":\"s3cr3t\",\"items\":[1,2");

    Assert.NotNull(sanitized);
    Assert.DoesNotContain("s3cr3t", sanitized);
  }

  [Fact]
  public void Sanitize_JsonGrande_RedigeAntesDeCortar()
  {
    var big = "{\"apiKey\":\"sk-live-123\",\"blob\":\"" + new string('x', AuditPayload.MaxLength * 2) + "\"}";

    var sanitized = AuditPayload.Sanitize(big);

    Assert.NotNull(sanitized);
    Assert.DoesNotContain("sk-live-123", sanitized);
    Assert.EndsWith(AuditPayload.TruncationMarker, sanitized);
    Assert.Equal(AuditPayload.MaxLength + AuditPayload.TruncationMarker.Length, sanitized!.Length);
  }

  [Fact]
  public void Sanitize_PayloadPequeno_NaoTrunca()
  {
    var sanitized = AuditPayload.Sanitize("""{"ok":true}""");

    Assert.Equal("""{"ok":true}""", sanitized);
  }

  [Fact]
  public void Redact_SenhaEmUrl_TrocaPorMarcador()
  {
    var redacted = AuditSecretRedactor.Redact("conectando em https://user:segredo@host/repo");

    Assert.DoesNotContain("segredo", redacted);
    Assert.Contains("https://user:***@host/repo", redacted);
  }
}
