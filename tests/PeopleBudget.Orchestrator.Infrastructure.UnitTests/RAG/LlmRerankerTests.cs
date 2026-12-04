
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Leitura da resposta do rerank (RIC-254).
///
/// <para>A regra que estes testes protegem: <b>nada que o modelo escreva pode piorar a busca</b>.
/// O rerank melhora a ordem quando a resposta e boa e devolve a ordem original quando nao e —
/// nunca uma lista curta, repetida ou com documento que nao estava no pool.</para>
/// </summary>
public class LLMRetrievalRerankerTests
{
  [Fact]
  public async Task RerankAsync_WhenModelRejectsCustomTemperature_UsesModelOrder()
  {
    var chatClient = Substitute.For<IChatClient>();
    chatClient
      .GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
      .Returns(call => call.ArgAt<ChatOptions?>(1)?.Temperature is not null
        ? throw new InvalidOperationException("Custom temperature is unsupported.")
        : new ChatResponse(new ChatMessage(ChatRole.Assistant, "[2,1]")));
    var factory = Substitute.For<IRagChatClientFactory>();
    factory.ResolveAsync(Arg.Any<CancellationToken>()).Returns(chatClient);
    var first = new KnowledgeSearchResult("first", 1, "first.md", EKnowledgeLane.ProjectKnowledge,
      1, 1, [], [], false);
    var second = first with { Content = "second", Source = "second.md" };

    var results = await new LlmReranker(factory, NullLogger<LlmReranker>.Instance)
      .RerankAsync("consulta", [first, second], 1);

    Assert.Equal(second, Assert.Single(results));
  }

  /// <summary>Resposta limpa vira posicoes base zero, na ordem pedida.</summary>
  [Fact]
  public void RespostaLimpa_ViraPosicoesBaseZero()
  {
    var ordem = LlmReranker.ParseOrder("[3,1,2]", 3);

    Assert.Equal([2, 0, 1], ordem);
  }

  /// <summary>
  /// Modelo costuma enfeitar a resposta com prosa ou cerca de codigo mesmo instruido a nao
  /// fazer. O array continua legivel, entao a resposta continua util.
  /// </summary>
  [Theory]
  [InlineData("Aqui esta a ordem: [2,1]")]
  [InlineData("```json\n[2,1]\n```")]
  [InlineData("[2,1] — o segundo responde melhor.")]
  [InlineData("{\"ordem\":[2,1]}")]
  public void RespostaComEnfeite_AindaELida(string answer)
  {
    Assert.Equal([1, 0], LlmReranker.ParseOrder(answer, 2));
  }

  /// <summary>
  /// Numero fora do pool e descartado: aceitar viraria indice invalido na lista de candidatos.
  /// </summary>
  [Fact]
  public void NumeroForaDoPool_EDescartado()
  {
    var ordem = LlmReranker.ParseOrder("[9,2,0,-1]", 3);

    Assert.Equal([1, 0, 2], ordem);
  }

  /// <summary>Repeticao entra uma vez so; o resto do pool completa a ordem.</summary>
  [Fact]
  public void Repeticao_EntraUmaVezSo()
  {
    var ordem = LlmReranker.ParseOrder("[2,2,2]", 3);

    Assert.Equal([1, 0, 2], ordem);
  }

  /// <summary>
  /// Resposta incompleta nao perde candidato: os omitidos entram no fim, na ordem da busca.
  /// Sem isso, um corte do modelo por limite de tokens sumiria com documentos.
  /// </summary>
  [Fact]
  public void RespostaIncompleta_CompletaComOrdemDaBusca()
  {
    var ordem = LlmReranker.ParseOrder("[4]", 4);

    Assert.Equal([3, 0, 1, 2], ordem);
    Assert.Equal(4, ordem.Distinct().Count());
  }

  /// <summary>
  /// Sem nada legivel a resposta e vazia, e quem chama mantem a ordem da busca. Vazio significa
  /// "nao sei", nunca "descarte os candidatos".
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("nao consegui ordenar")]
  [InlineData("[nao, um, array]")]
  public void RespostaIlegivel_ResultaEmOrdemVazia(string? answer)
  {
    Assert.Empty(LlmReranker.ParseOrder(answer, 3));
  }

  /// <summary>
  /// Qualquer ordem valida e uma PERMUTACAO do pool: mesmo tamanho, sem repeticao, sem indice
  /// de fora. E a invariante que impede o rerank de perder ou inventar documento.
  /// </summary>
  [Theory]
  [InlineData("[1,2,3,4,5]")]
  [InlineData("[5,4,3,2,1]")]
  [InlineData("[3,3,1]")]
  [InlineData("[99,1]")]
  public void OrdemValida_ESempreUmaPermutacaoDoPool(string answer)
  {
    var ordem = LlmReranker.ParseOrder(answer, 5);

    Assert.Equal(5, ordem.Count);
    Assert.Equal(5, ordem.Distinct().Count());
    Assert.All(ordem, position => Assert.InRange(position, 0, 4));
  }
}
