using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.RAG;

/// <summary>
/// Cobre o classificador sobre o IChatClient: fallback Hybrid quando nao ha conexao e o
/// mapeamento da resposta do modelo para a estrategia de retrieval.
/// </summary>
public class LLMQueryClassifierTests
{
  private readonly IRagChatClientFactory _chatClientFactory = Substitute.For<IRagChatClientFactory>();

  [Fact]
  public async Task ClassifyAsync_WhenNoChatClient_ReturnsHybridFallback()
  {
    _chatClientFactory.ResolveAsync(Arg.Any<CancellationToken>()).Returns((IChatClient?)null);

    var strategy = await new LlmQueryClassifier(_chatClientFactory).ClassifyAsync("qualquer consulta");

    Assert.Equal(ERetrievalStrategy.Hybrid, strategy);
  }

  [Theory]
  [InlineData("Exact", ERetrievalStrategy.Exact)]
  [InlineData("semantic", ERetrievalStrategy.Semantic)]
  [InlineData("HYBRID", ERetrievalStrategy.Hybrid)]
  [InlineData("graph", ERetrievalStrategy.Graph)]
  [InlineData("resposta inesperada", ERetrievalStrategy.Semantic)]
  public async Task ClassifyAsync_MapsModelAnswerToStrategy(string answer, ERetrievalStrategy expected)
  {
    var chatClient = Substitute.For<IChatClient>();
    chatClient
      .GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
      .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
    _chatClientFactory.ResolveAsync(Arg.Any<CancellationToken>()).Returns(chatClient);

    var strategy = await new LlmQueryClassifier(_chatClientFactory).ClassifyAsync("consulta");

    Assert.Equal(expected, strategy);
  }

  [Fact]
  public async Task ClassifyAsync_WhenModelRejectsCustomTemperature_ReturnsModelStrategy()
  {
    var chatClient = Substitute.For<IChatClient>();
    chatClient
      .GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
      .Returns(call => call.ArgAt<ChatOptions?>(1)?.Temperature is not null
        ? throw new InvalidOperationException("Custom temperature is unsupported.")
        : new ChatResponse(new ChatMessage(ChatRole.Assistant, "Exact")));
    _chatClientFactory.ResolveAsync(Arg.Any<CancellationToken>()).Returns(chatClient);

    var strategy = await new LlmQueryClassifier(_chatClientFactory).ClassifyAsync("DRHOPERACAO-976");

    Assert.Equal(ERetrievalStrategy.Exact, strategy);
  }
}
