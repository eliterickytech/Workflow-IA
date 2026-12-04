using System.Net;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Guarda a retirada do gate de perfil da Sincronizacao do Ambiente.
///
/// <para>O principal do <c>TestAuthHandler</c> traz <c>globalAdmin=true</c>. Enquanto o
/// controller recusava Administrador Global, os tres endpoints respondiam
/// <c>403 global_admin_sync_not_applicable</c> — e o admin ficava sem o unico processo
/// que materializa os espelhos de skill dos harness, entao correcao feita no banco
/// nunca chegava ao arquivo que a CLI le.</para>
///
/// <para>O status esperado hoje NAO e 200: o principal de teste nao carrega claim de
/// usuario, entao <c>Identity()</c> e nulo e a resposta e 400. O que estes testes fixam
/// e que a recusa deixou de ser POR PERFIL — qualquer 403 aqui e a regra velha de volta.</para>
/// </summary>
[Collection("Integration")]
public class EnvironmentSyncControllerTests
{
  private readonly HttpClient _client;

  public EnvironmentSyncControllerTests(CustomWebApplicationFactory factory)
    => _client = factory.CreateClient();

  [Fact]
  public async Task GetState_AsGlobalAdmin_IsNotForbidden()
  {
    var response = await _client.GetAsync("/api/environment-sync");

    Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task Run_AsGlobalAdmin_IsNotForbidden()
  {
    var response = await _client.PostAsync("/api/environment-sync", content: null);

    Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task RunSkillsProcess_AsGlobalAdmin_IsNotForbidden()
  {
    var response = await _client.PostAsync("/api/environment-sync/skills", content: null);

    Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
  }
}
