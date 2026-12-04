using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

// "Pergunte para IA" (RIC-20): retrieval por palavra-chave (Mongo, sem OpenAI) +
// geracao via CLI. Em base vazia o retrieval retorna 0 hits e o gerador (externo, CLI)
// nunca e chamado, entao todos os caminhos abaixo sao deterministicos (HasAnswer=false).
[Collection("Integration")]
public class AskAiControllerTests
{
  private readonly HttpClient _client;

  public AskAiControllerTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  [Fact]
  public async Task Ask_EmptyQuestion_ReturnsNoAnswerWithDefaultMode()
  {
    // Pergunta vazia: curto-circuito antes de qualquer busca/geracao.
    var request = new AskKnowledgeRequest("", null);

    var response = await _client.PostAsJsonAsync("/api/ask-ai/ask", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<AskKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.False(result!.HasAnswer);
    Assert.Null(result.Answer);
    Assert.Empty(result.Sources);
    Assert.Equal("direct", result.Mode);
  }

  [Fact]
  public async Task Ask_WhitespaceQuestion_WithGuideMode_EchoesStyle()
  {
    // O "mode" da tela e o ESTILO da resposta; "guide" deve ser ecoado.
    var request = new AskKnowledgeRequest("   ", "guide");

    var response = await _client.PostAsJsonAsync("/api/ask-ai/ask", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<AskKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.False(result!.HasAnswer);
    Assert.Equal("guide", result.Mode);
  }

  [Fact]
  public async Task Ask_InvalidMode_DefaultsToDirect()
  {
    // Estilo desconhecido cai no default "direct".
    var request = new AskKnowledgeRequest("", "xpto-invalido");

    var response = await _client.PostAsJsonAsync("/api/ask-ai/ask", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<AskKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.Equal("direct", result.Mode);
  }

  [Fact]
  public async Task Ask_RealQuestionOnEmptyKnowledgeBase_ReturnsNoAnswer()
  {
    // Busca por palavra-chave em colecoes RAG vazias -> 0 hits -> sem alucinar.
    var request = new AskKnowledgeRequest("orcamento de colaboradores por centro de custo");

    var response = await _client.PostAsJsonAsync("/api/ask-ai/ask", request);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<AskKnowledgeResponse>();
    Assert.NotNull(result);
    Assert.False(result!.HasAnswer);
    Assert.Empty(result.Sources);
  }
}
