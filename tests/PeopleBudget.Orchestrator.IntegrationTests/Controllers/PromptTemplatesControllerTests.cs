using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Catalogo de prompt templates (/api/prompt-templates). Qualquer usuario autenticado
/// lista, abre e cria os modelos de projeto; os compartilhados (sem projeto) so aparecem
/// para o Administrador Global. GetById inexistente lanca PromptTemplateNotFoundException,
/// mapeada para 404 pelo GlobalExceptionHandler.
/// </summary>
[Collection("Integration")]
public class PromptTemplatesControllerTests
{
  private readonly HttpClient _client;

  public PromptTemplatesControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task List_ReturnsOk()
  {
    var response = await _client.GetAsync("/api/prompt-templates");

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var templates = await response.Content.ReadFromJsonAsync<List<PromptTemplateDto>>();
    Assert.NotNull(templates);
  }

  [Fact]
  public async Task Create_ReturnsCreated()
  {
    // CreatePromptTemplateRequest(Name, Content, DisplayName?, GroupBy?, Description?, Tooltip?, Version?)
    var request = new CreatePromptTemplateRequest(
      "Test Template", "Conteudo do prompt", null, null, null, null, "v1");

    var response = await _client.PostAsJsonAsync("/api/prompt-templates", request);

    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var template = await response.Content.ReadFromJsonAsync<PromptTemplateDto>();
    Assert.NotNull(template);
    Assert.Equal("Test Template", template!.Name);
    Assert.Equal("Conteudo do prompt", template.Content);
  }

  [Fact]
  public async Task GetById_AfterCreate_ReturnsTemplate()
  {
    var request = new CreatePromptTemplateRequest(
      "GetById Template", "Corpo", null, null, null, null, null);

    var createResponse = await _client.PostAsJsonAsync("/api/prompt-templates", request);
    var created = await createResponse.Content.ReadFromJsonAsync<PromptTemplateDto>();

    var getResponse = await _client.GetAsync($"/api/prompt-templates/{created!.Id}");

    Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    var template = await getResponse.Content.ReadFromJsonAsync<PromptTemplateDto>();
    Assert.Equal(created.Id, template!.Id);
  }

  [Fact]
  public async Task GetById_WhenNotFound_Returns404()
  {
    var response = await _client.GetAsync($"/api/prompt-templates/{Guid.NewGuid()}");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }
}
