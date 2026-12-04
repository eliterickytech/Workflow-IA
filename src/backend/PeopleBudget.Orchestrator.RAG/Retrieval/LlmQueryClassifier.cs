using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.RAG.Retrieval;

public class LlmQueryClassifier : IRagQueryClassifier
{
  private const string SystemPrompt =
    """
    You are a query classifier. Given a user query, classify the best retrieval strategy.
    Return ONLY one of: Exact, Semantic, Hybrid, Graph
    - Exact: for specific IDs, names, or exact matches
    - Semantic: for conceptual or meaning-based queries
    - Hybrid: for queries combining exact and semantic elements
    - Graph: for relationship-based queries
    """;

  private readonly IRagChatClientFactory _chatClientFactory;

  public LlmQueryClassifier(IRagChatClientFactory chatClientFactory)
  {
    _chatClientFactory = chatClientFactory;
  }

  public async Task<ERetrievalStrategy> ClassifyAsync(
    string query, string? userIdOrEmail = null, CancellationToken ct = default)
  {
    var chatClient = await _chatClientFactory.ResolveAsync(ct);
    if (chatClient is null)
      return ERetrievalStrategy.Hybrid;

    var messages = new List<ChatMessage>
    {
      new(ChatRole.System, SystemPrompt),
      new(ChatRole.User, query)
    };

    var options = new ChatOptions { MaxOutputTokens = 10 };

    var response = await chatClient.GetResponseAsync(messages, options, ct);

    return response.Text.Trim().ToLowerInvariant() switch
    {
      "exact" => ERetrievalStrategy.Exact,
      "semantic" => ERetrievalStrategy.Semantic,
      "hybrid" => ERetrievalStrategy.Hybrid,
      "graph" => ERetrievalStrategy.Graph,
      _ => ERetrievalStrategy.Semantic
    };
  }
}
