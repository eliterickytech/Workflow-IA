using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// Reindexacao de conhecimento DOCUMENTAL. As fontes vem da colecao rag_folder_sources
// (Mongo); em base vazia nao ha fontes -> nenhum arquivo lido, nenhum embedding gerado.
// O endpoint sempre responde 200 com um ReindexDocumentKnowledgeResponse valido
// (contadores zerados e/ou warnings de configuracao), sem depender de servico externo.
[Collection("RagApi")]
public class RagReindexTests
{
  private readonly HttpClient _client;

  public RagReindexTests(RagApiWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Reindex_OnEmptySources_ReturnsOk()
  {
    var request = new ReindexDocumentKnowledgeRequest();

    var response = await _client.PostAsJsonAsync("/api/rag/reindex", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<ReindexDocumentKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.Equal(0, result!.SourcesIndexed);
    Assert.NotNull(result.IndexedCategories);
    Assert.NotNull(result.Warnings);
  }

  [Fact]
  public async Task Reindex_WithForceFullReindex_ReturnsOk()
  {
    var request = new ReindexDocumentKnowledgeRequest(null, ForceFullReindex: true);

    var response = await _client.PostAsJsonAsync("/api/rag/reindex", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<ReindexDocumentKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.Equal(0, result!.SourcesIndexed);
  }

  [Fact]
  public async Task Reindex_WithCategoryFilter_ReturnsOk()
  {
    var request = new ReindexDocumentKnowledgeRequest(
      new List<string> { "docs" }, false);

    var response = await _client.PostAsJsonAsync("/api/rag/reindex", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<ReindexDocumentKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.Empty(result!.IndexedCategories);
  }
}
