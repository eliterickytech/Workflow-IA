using System.Net;
using System.Text.Json;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// RAG (vetorial/hibrido). Sem provider OpenAI (llm_providers vazio) os embeddings
// resolvem para vetor vazio e o Atlas Vector Search nao existe no mongod efemero, entao
// a busca cai nos fallbacks locais (regex/filesystem) e retorna lista vazia. A indexacao
// persiste o documento no Mongo mesmo com embedding vazio (nao lanca).
[Collection("RagApi")]
public class RagControllerTests
{
  private readonly HttpClient _client;

  public RagControllerTests(RagApiWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Search_OnEmptyIndex_ReturnsOkEmptyList()
  {
    var request = new SearchDocumentsRequest("planejamento orcamentario");

    var response = await _client.PostAsJsonAsync("/api/rag/searchSemantic", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var results = await response.Content.ReadFromJsonAsync<List<RAGSearchResultDto>>();
    Assert.NotNull(results);
    Assert.Empty(results!);
  }

  [Fact]
  public async Task Search_WithCustomTopK_ReturnsOk()
  {
    var request = new SearchDocumentsRequest("headcount", TopK: 3);

    var response = await _client.PostAsJsonAsync("/api/rag/searchSemantic", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var results = await response.Content.ReadFromJsonAsync<List<RAGSearchResultDto>>();
    Assert.NotNull(results);
  }

  /// <summary>
  /// O contrato passou a receber CAMINHO, nao conteudo: quem indexa informa onde esta o
  /// arquivo e de quem ele e, e o RAG le o disco, fatia e vetoriza. Antes cada chamador
  /// reimplementava a leitura a seu modo.
  /// </summary>
  [Fact]
  public async Task Documents_IndexaCaminhoDeArquivo()
  {
    var arquivo = Path.Combine(Path.GetTempPath(), $"rag-{Guid.NewGuid():N}.md");
    await File.WriteAllTextAsync(
      arquivo, "# Titulo" + Environment.NewLine + Environment.NewLine + "Conteudo de teste.");

    try
    {
      var request = new
      {
        path = arquivo,
        projectId = TestAuthHandler.Project.Id.Value,
        category = "integration-test"
      };

      var response = await _client.PostAsJsonAsync("/api/rag/documents", request);

      Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      var body = await response.Content.ReadFromJsonAsync<JsonElement>();
      Assert.Equal(1, body.GetProperty("filesIndexed").GetInt32());
    }
    finally
    {
      File.Delete(arquivo);
    }
  }

  /// <summary>
  /// Caminho inexistente devolve zero, nao erro: quem indexa costuma passar caminho vindo de
  /// configuracao, e uma pasta ainda nao criada nao pode derrubar a operacao.
  /// </summary>
  [Fact]
  public async Task Documents_CaminhoInexistente_DevolveZeroSemErro()
  {
    var request = new
    {
      path = Path.Combine(Path.GetTempPath(), "pasta-que-nao-existe-" + Guid.NewGuid().ToString("N")),
      projectId = TestAuthHandler.Project.Id.Value
    };

    var response = await _client.PostAsJsonAsync("/api/rag/documents", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<JsonElement>();
    Assert.Equal(0, body.GetProperty("filesIndexed").GetInt32());
  }

  /// <summary>A busca lexical ganhou rota propria: antes so existia como degradacao interna.</summary>
  [Fact]
  public async Task SearchTextSearch_RespondeSemEmbedding()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/rag/searchTextSearch", new { query = "orcamento", topK = 5 });

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }
}
