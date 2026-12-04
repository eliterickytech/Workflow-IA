using System.Net;
using System.Net.Http.Json;
using PeopleBudget.Orchestrator.API.Middleware;

namespace PeopleBudget.Orchestrator.IntegrationTests.Controllers;

/// <summary>
/// Encaminhamento de <c>/api/rag/**</c> da API para o host do RAG.
///
/// <para>O RAG roda em outro host. Em desenvolvimento o proxy do vite podia mandar
/// <c>/api/rag</c> direto para a outra porta, mas com o Portal embutido quem serve o frontend e
/// esta API e nao existe proxy nenhum: as chamadas batiam aqui e voltavam 404, e as telas de
/// conhecimento ficavam vazias sem dizer por que. Encaminhar daqui faz o caminho de
/// desenvolvimento ser o MESMO que roda embutido.</para>
///
/// <para>Nesta suite a RAG.Api nao esta no ar - e e justamente isso que se quer exercitar: o
/// encaminhamento tem de ACONTECER (503 do host ausente) em vez de a rota se comportar como
/// inexistente (404).</para>
/// </summary>
[Collection("Integration")]
public class RagForwardingTests
{
  private readonly HttpClient _client;

  public RagForwardingTests(CustomWebApplicationFactory factory)
  {
    _client = factory.CreateClient();
  }

  /// <summary>
  /// 404 diria "essa rota nao existe" e mandaria quem investiga procurar erro de digitacao na
  /// URL; 503 diz que a rota existe e o destino nao respondeu.
  /// </summary>
  [Theory]
  [InlineData("/api/rag/health")]
  [InlineData("/api/rag/sources")]
  [InlineData("/api/rag/documents")]
  public async Task RotasDeRag_SaoEncaminhadas_NaoTratadasComoInexistentes(string rota)
  {
    var response = await _client.GetAsync(rota);

    Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
  }

  /// <summary>A resposta de indisponibilidade diz QUAL host nao respondeu e o que configurar -
  /// sem isso, o 503 vira adivinhacao.</summary>
  [Fact]
  public async Task RagForaDoAr_RespondeDizendoOQueFazer()
  {
    var response = await _client.GetAsync("/api/rag/health");
    var corpo = await response.Content.ReadAsStringAsync();

    Assert.Contains("RAG", corpo, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("Rag:BaseUrl", corpo);
  }

  /// <summary>O corpo do POST precisa atravessar: a busca semantica manda a pergunta no corpo, e
  /// um proxy que so repassa GET deixaria a tela de busca muda.</summary>
  [Fact]
  public async Task PostComCorpo_TambemEEncaminhado()
  {
    var response = await _client.PostAsJsonAsync(
      "/api/rag/searchSemantic", new { query = "orcamento", topK = 3 });

    Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
  }

  /// <summary>Rota que NAO e de RAG nao pode ser capturada pelo encaminhamento; o prefixo e
  /// estreito de proposito.</summary>
  [Theory]
  [InlineData("/api/Activities")]
  [InlineData("/api/Workflows")]
  public async Task RotasQueNaoSaoDeRag_NaoSaoEncaminhadas(string rota)
  {
    var response = await _client.GetAsync(rota);

    Assert.NotEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
  }

  /// <summary>O prefixo e o contrato entre a API e o frontend; mudar um lado sem o outro
  /// reabre exatamente o defeito que este middleware fechou.</summary>
  [Fact]
  public void Prefixo_EstaEstavel()
  {
    Assert.Equal("/api/rag", RagForwardingMiddleware.Prefix);
  }
}
