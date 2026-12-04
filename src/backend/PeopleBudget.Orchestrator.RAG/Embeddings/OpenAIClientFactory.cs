using OpenAI;

namespace PeopleBudget.Orchestrator.RAG.Embeddings;

public interface IOpenAIClientFactory
{
  Task<OpenAIClient?> CreateAsync(CancellationToken ct = default);
}

public class OpenAIClientFactory : IOpenAIClientFactory
{
  private readonly IOpenAIConnectionResolver _connectionResolver;

  public OpenAIClientFactory(IOpenAIConnectionResolver connectionResolver)
  {
    _connectionResolver = connectionResolver;
  }

  public async Task<OpenAIClient?> CreateAsync(CancellationToken ct = default)
  {
    var connection = await _connectionResolver.ResolveAsync(ct);
    return connection is null ? null : new OpenAIClient(connection.ApiKey);
  }
}
