using System.Net;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>Cobre o gate de administrador do endpoint de integridade referencial
/// (RIC-99, frente 3). O usuario de teste tem role "api-user" (nao "admin"),
/// entao o endpoint deve responder 403.</summary>
[Collection("Integration")]
public class CatalogSyncControllerTests
{
  private readonly HttpClient _client;

  public CatalogSyncControllerTests(CustomWebApplicationFactory factory) => _client = factory.CreateClient();

  [Fact]
  public async Task Integrity_WithoutAdminRole_IsForbidden()
  {
    var response = await _client.GetAsync("/api/catalog-sync/integrity");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
