using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.RAG.Retrieval;

/// <summary>
/// Listwise reranker over the configured chat connection (RIC-254).
///
/// <para>One call per search, regardless of pool size: the candidates are numbered in the
/// prompt and the model answers with the numbers in relevance order. Everything the model
/// returns is validated against the pool before it is used — an answer that names documents
/// outside the pool, or repeats one, degrades to the retrieval order instead of corrupting it.
/// </para>
/// </summary>
public sealed class LlmReranker : IRagReranker
{
  private const string SystemPrompt =
    """
    You rank search results. You will receive a QUERY and a numbered list of CANDIDATE
    passages. Order the candidates by how well each one ANSWERS the query, best first.

    Judge whether the passage contains the answer, not whether it shares vocabulary with the
    query. A passage that merely mentions the same terms ranks below one that resolves the
    question.

    Answer with a JSON array of candidate numbers, best first, and nothing else.
    Example: [4,1,7,2,9]
    Include every candidate number exactly once. Do not add prose, keys or code fences.
    """;

  private readonly IRagChatClientFactory _chatClientFactory;
  private readonly ILogger<LlmReranker> _logger;

  public LlmReranker(
    IRagChatClientFactory chatClientFactory,
    ILogger<LlmReranker> logger)
  {
    _chatClientFactory = chatClientFactory;
    _logger = logger;
  }

  /// <summary>How much of each candidate the model sees. Enough to judge, short enough that a
  /// pool of thirty stays within a single call.</summary>
  private const int SnippetChars = 400;

  public async Task<IReadOnlyList<KnowledgeSearchResult>> RerankAsync(
    string query,
    IReadOnlyList<KnowledgeSearchResult> candidates,
    int topN,
    string? userIdOrEmail = null,
    CancellationToken ct = default)
  {
    var keep = Math.Max(1, topN);

    if (candidates.Count <= 1 || candidates.Count <= keep)
      return Truncate(candidates, keep);

    var chatClient = await _chatClientFactory.ResolveAsync(ct);
    if (chatClient is null)
    {
      _logger.LogDebug("No AI connection configured; keeping retrieval order for {Count} candidates.", candidates.Count);
      return Truncate(candidates, keep);
    }

    try
    {
      var messages = new List<ChatMessage>
      {
        new(ChatRole.System, SystemPrompt),
        new(ChatRole.User, BuildUserPrompt(query, candidates))
      };

      var options = new ChatOptions
      {
        MaxOutputTokens = 16 + (candidates.Count * 6)
      };

      var response = await chatClient.GetResponseAsync(messages, options, ct);
      var order = ParseOrder(response.Text, candidates.Count);

      if (order.Count == 0)
      {
        _logger.LogDebug("Reranker answer had no usable order; keeping retrieval order.");
        return Truncate(candidates, keep);
      }

      return order.Take(keep).Select(index => candidates[index]).ToList();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "Reranker failed; keeping retrieval order for {Count} candidates.", candidates.Count);
      return Truncate(candidates, keep);
    }
  }

  /// <summary>
  /// Numbers the candidates for the model. The source path goes in because it carries real
  /// signal about scope, and the snippet is trimmed so pool size drives cost linearly and
  /// predictably.
  /// </summary>
  /// <param name="query">The query being answered.</param>
  /// <param name="candidates">Candidate pool.</param>
  /// <returns>The user message.</returns>
  private static string BuildUserPrompt(string query, IReadOnlyList<KnowledgeSearchResult> candidates)
  {
    var builder = new StringBuilder();
    builder.Append("QUERY: ").AppendLine(query).AppendLine().AppendLine("CANDIDATES:");

    for (var index = 0; index < candidates.Count; index++)
    {
      var candidate = candidates[index];
      var content = candidate.Content ?? string.Empty;
      var snippet = content.Length <= SnippetChars ? content : content[..SnippetChars];

      builder
        .Append('[').Append(index + 1).Append("] source=").AppendLine(candidate.Source)
        .AppendLine(snippet.ReplaceLineEndings(" ").Trim())
        .AppendLine();
    }

    return builder.ToString();
  }

  /// <summary>
  /// Reads the answer as zero-based positions, keeping only what is valid: numbers inside the
  /// pool, each one once. Candidates the model omitted are appended in retrieval order, so a
  /// truncated answer still yields a complete ranking.
  /// </summary>
  /// <param name="answer">Raw model answer.</param>
  /// <param name="poolSize">Number of candidates offered.</param>
  /// <returns>Zero-based positions, or an empty list when nothing could be read.</returns>
  internal static List<int> ParseOrder(string? answer, int poolSize)
  {
    if (string.IsNullOrWhiteSpace(answer))
      return [];

    var start = answer.IndexOf('[');
    var end = answer.LastIndexOf(']');
    if (start < 0 || end <= start)
      return [];

    List<int> parsed;
    try
    {
      using var document = JsonDocument.Parse(answer[start..(end + 1)]);
      if (document.RootElement.ValueKind != JsonValueKind.Array)
        return [];

      parsed = document.RootElement
        .EnumerateArray()
        .Where(element => element.ValueKind == JsonValueKind.Number)
        .Select(element => element.GetInt32())
        .ToList();
    }
    catch (JsonException)
    {
      return [];
    }

    var seen = new HashSet<int>();
    var order = new List<int>(poolSize);

    foreach (var number in parsed)
    {
      var position = number - 1;
      if (position >= 0 && position < poolSize && seen.Add(position))
        order.Add(position);
    }

    if (order.Count == 0)
      return [];

    for (var position = 0; position < poolSize; position++)
      if (seen.Add(position))
        order.Add(position);

    return order;
  }

  /// <summary>Keeps the head of the pool in retrieval order.</summary>
  /// <param name="candidates">Candidate pool.</param>
  /// <param name="keep">How many to keep.</param>
  /// <returns>At most <paramref name="keep"/> candidates.</returns>
  private static IReadOnlyList<KnowledgeSearchResult> Truncate(
    IReadOnlyList<KnowledgeSearchResult> candidates,
    int keep)
    => candidates.Count <= keep ? candidates : candidates.Take(keep).ToList();
}
