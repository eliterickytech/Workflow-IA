using System.Net;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Busca de issue do Jira para autopreencher a Nova Atividade. A validacao de FORMATO
// da chave acontece ANTES de qualquer resolucao de credencial/HTTP: chave invalida
// lanca DomainException, que o GlobalExceptionHandler mapeia para 422. O caminho com
// chave valida depende do Jira DC real (host/token + rede) e fica marcado como externo.
[Collection("Integration")]
public class JiraControllerTests
{
  private readonly HttpClient _client;

  public JiraControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task GetIssue_KeyWithoutDash_ReturnsUnprocessableEntity()
  {
    // "notanissuekey" nao casa ^[A-Za-z][A-Za-z0-9]+-\d+$ -> DomainException -> 422.
    var response = await _client.GetAsync("/api/jira/issue/notanissuekey");

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }

  [Fact]
  public async Task GetIssue_KeyStartingWithDigit_ReturnsUnprocessableEntity()
  {
    // Chave precisa comecar por letra; "123-456" -> formato invalido -> 422.
    var response = await _client.GetAsync("/api/jira/issue/123-456");

    Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
  }
}
