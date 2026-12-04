using System.Net;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Testes de integracao full-stack do AuditController (GET /api/audit-logs).
///
/// O endpoint e admin-only: exige claim de role == "admin". O TestAuthHandler
/// autentica como role "api-user", portanto o comportamento alcancavel e 403
/// (Forbid) em todos os cenarios. A listagem em si (200 com PagedResult) so seria
/// exercitavel com um handler de auth admin — nao alteravel por este teste.
/// </summary>
[Collection("Integration")]
public class AuditControllerTests
{
  private readonly HttpClient _client;

  public AuditControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_NonAdmin_ReturnsForbidden()
  {
    // ACHADO/EXTERNO: role de teste != admin -> IsAdmin() false -> Forbid() (403).
    var response = await _client.GetAsync("/api/audit-logs");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task List_WithFilters_NonAdmin_ReturnsForbidden()
  {
    var response = await _client.GetAsync(
      "/api/audit-logs?action=password_changed&page=1&pageSize=50");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  /// <summary>GET /api/audit-logs/summary tambem e admin-only (403 para nao-admin).</summary>
  [Fact]
  public async Task Summary_NonAdmin_ReturnsForbidden()
  {
    var response = await _client.GetAsync("/api/audit-logs/summary");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
