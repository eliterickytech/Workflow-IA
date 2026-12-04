using System.Collections.Concurrent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using OpenAI;

namespace PeopleBudget.Orchestrator.RAG.Embeddings;

/// <summary>
/// Resolves an <see cref="IChatClient"/> (Microsoft.Extensions.AI) for the RAG layer from the
/// per-user connection resolved by <see cref="IOpenAIConnectionResolver"/>. Returns
/// <c>null</c> when no connection is available so callers can fall back gracefully.
/// </summary>
public interface IRagChatClientFactory
{
  Task<IChatClient?> ResolveAsync(CancellationToken ct = default);
  Task<IChatClient?> ResolveForProviderAsync(Guid providerId, CancellationToken ct = default)
    => Task.FromResult<IChatClient?>(null);
}

/// <inheritdoc />
public sealed class RagChatClientFactory : IRagChatClientFactory
{
  private readonly IOpenAIConnectionResolver _connectionResolver;
  private readonly IDistributedCache _cache;

  private readonly ConcurrentDictionary<string, IChatClient> _clients = new();

  public RagChatClientFactory(IOpenAIConnectionResolver connectionResolver, IDistributedCache cache)
  {
    _connectionResolver = connectionResolver;
    _cache = cache;
  }

  /// <inheritdoc />
  public async Task<IChatClient?> ResolveAsync(CancellationToken ct = default)
  {
    var connection = await _connectionResolver.ResolveAsync(ct);
    if (connection is null)
      return null;

    var key = $"{connection.ChatModel}|{connection.ApiKey}";
    return _clients.GetOrAdd(key, _ => Build(connection));
  }

  public async Task<IChatClient?> ResolveForProviderAsync(Guid providerId, CancellationToken ct = default)
  {
    var connection = await _connectionResolver.ResolveForProviderAsync(providerId, ct);
    if (connection is null) return null;
    return _clients.GetOrAdd($"{connection.ChatModel}|{connection.ApiKey}", _ => Build(connection));
  }

  private IChatClient Build(ResolvedOpenAIConnection connection)
    => new OpenAIClient(connection.ApiKey)
      .GetChatClient(connection.ChatModel)
      .AsIChatClient()
      .AsBuilder()
      .UseDistributedCache(_cache)
      .UseOpenTelemetry()
      .Build();
}
