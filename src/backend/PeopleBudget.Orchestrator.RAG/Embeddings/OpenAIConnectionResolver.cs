using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Security;
using PeopleBudget.Orchestrator.Domain.Aggregates.AiProvider;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.RAG.Configuration;

namespace PeopleBudget.Orchestrator.RAG.Embeddings;

public record ResolvedOpenAIConnection(
  string ApiKey,
  string ChatModel,
  string EmbeddingModel,
  string Source);

public interface IOpenAIConnectionResolver
{
  Task<ResolvedOpenAIConnection?> ResolveAsync(CancellationToken ct = default);
  Task<ResolvedOpenAIConnection?> ResolveForProviderAsync(Guid providerId, CancellationToken ct = default)
    => Task.FromResult<ResolvedOpenAIConnection?>(null);
}

public class OpenAIConnectionResolver : IOpenAIConnectionResolver
{
  private readonly AiSettings _settings;
  private readonly IAiProviderRepository _providerRepository;
  private readonly IUserRepository _userRepository;
  private readonly ISecretProtector _secretProtector;
  private readonly IOpenAIConnectionContextAccessor _contextAccessor;
  private readonly ILogger<OpenAIConnectionResolver> _logger;

  public OpenAIConnectionResolver(
    IOptions<AiSettings> settings,
    IAiProviderRepository providerRepository,
    IUserRepository userRepository,
    ISecretProtector secretProtector,
    IOpenAIConnectionContextAccessor contextAccessor,
    ILogger<OpenAIConnectionResolver> logger)
  {
    _settings = settings.Value;
    _providerRepository = providerRepository;
    _userRepository = userRepository;
    _secretProtector = secretProtector;
    _contextAccessor = contextAccessor;
    _logger = logger;
  }

  public async Task<ResolvedOpenAIConnection?> ResolveAsync(CancellationToken ct = default)
  {
    try
    {
      var userConnection = await ResolveFromUserAsync(ct);
      if (userConnection is not null)
        return userConnection;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(
        ex,
        "Failed to resolve OpenAI connection from database providers or user tokens.");
    }

    _logger.LogWarning(
      "Nenhuma chave OpenAI utilizavel em users.projects[].llmProviders[].apiTokenEncrypted — "
      + "a UNICA fonte lida. A busca segue por indice lexico (sem embeddings), que acha menos. "
      + "Para ligar a busca semantica, cadastre o token em Configuracao pessoal. "
      + "A colecao llm_providers NAO guarda chave desde a M093 e nao e consultada aqui.");

    return null;
  }

  public Task<ResolvedOpenAIConnection?> ResolveForProviderAsync(Guid providerId, CancellationToken ct = default)
    => ResolveFromUserAsync(ct, providerId);

  private async Task<ResolvedOpenAIConnection?> ResolveFromUserAsync(CancellationToken ct, Guid? selectedProviderId = null)
  {
    var userIdOrEmail = _contextAccessor.UserIdOrEmail;
    if (string.IsNullOrWhiteSpace(userIdOrEmail))
      return null;

    var user = await ResolveUserAsync(userIdOrEmail.Trim(), ct);
    if (user is null || !user.AnyActive)
      return null;

    var resolved = ResolveUsableKey(user, selectedProviderId);
    if (resolved is null)
      return null;

    var (apiKey, providerId) = resolved.Value;
    var provider = await _providerRepository.GetByIdAsync(providerId, ct);
    if (selectedProviderId is not null && (provider is null || !provider.IsActive
      || provider.Name.ToLowerInvariant() is not ("openai" or "codex" or "gpt")))
      return null;
    return new ResolvedOpenAIConnection(
      apiKey,
      ResolveChatModel(provider),
      ResolveEmbeddingModel(),
      $"User:{user.PrimaryEmail}");
  }

  /// <summary>
  /// Finds a usable OpenAI key among the user's configured providers so the RAG internals
  /// (embeddings, query classifier, retrieval evaluator) can run on an API key even when the
  /// person's DEFAULT provider is a CLI provider used for chat/generation. This enables the
  /// hybrid setup — CLI for generation (flat-rate) plus an OpenAI key just for embeddings.
  /// The preferred provider is tried first; the remaining ones are the fallback.
  /// </summary>
  /// <param name="user">Resolved user whose encrypted provider keys are scanned.</param>
  /// <returns>The usable (trimmed) key and the provider it belongs to, or null when none is usable.</returns>
  private (string ApiKey, AiProviderId ProviderId)? ResolveUsableKey(Domain.Aggregates.User.User user, Guid? selectedProviderId = null)
  {
    var refs = user.Projects
      .Where(membership => membership.IsActive && (_contextAccessor.ProjectId is null || membership.ProjectId.Value == _contextAccessor.ProjectId))
      .SelectMany(membership => membership.LlmProviders)
      .Where(reference => !string.IsNullOrEmpty(reference.ApiTokenEncrypted))
      .Where(reference => selectedProviderId is null || reference.LlmProviderId.Value == selectedProviderId)
      .ToList();

    if (refs.Count == 0)
      return null;

    var ordered = user.DefaultLlmProviderId is { } preferred
      ? refs.Where(reference => reference.LlmProviderId == preferred)
            .Concat(refs.Where(reference => reference.LlmProviderId != preferred))
      : refs;

    foreach (var reference in ordered)
    {
      string apiKey;
      try
      {
        apiKey = _secretProtector.Unprotect(reference.ApiTokenEncrypted!);
      }
      catch (Exception ex)
      {
        _logger.LogWarning(ex, "Falha ao decifrar apiToken OpenAI do usuario.");
        continue;
      }

      if (IsUsableApiKey(apiKey))
        return (apiKey.Trim(), reference.LlmProviderId);
    }

    return null;
  }

  private async Task<Domain.Aggregates.User.User?> ResolveUserAsync(
    string userIdOrEmail,
    CancellationToken ct)
  {
    if (Guid.TryParse(userIdOrEmail, out _))
      return await _userRepository.GetByIdAsync(UserId.FromString(userIdOrEmail), ct);

    return await _userRepository.GetByEmailAsync(userIdOrEmail, ct);
  }

  /// <summary>
  /// Modelo de chat, com o BANCO vencendo o arquivo.
  ///
  /// <para>A ordem estava invertida: o <c>Ai:ChatModel</c> do appsettings tinha precedencia
  /// sobre o provider cadastrado no Portal, entao o que o operador escolhia na tela era
  /// ignorado em silencio. E o valor que estava no arquivo era <c>gpt-5.4</c>, que nao existe
  /// na OpenAI — toda chamada pelo canal ApiKey pediria um modelo inexistente. Como a
  /// estrategia e 100% CLI, isso nunca chegou a disparar, mas estava armado.</para>
  ///
  /// <para>Agora vale o principio geral: configuracao que o Portal grava mora no banco, e o
  /// appsettings e so o ultimo recurso de quem ainda nao cadastrou provider nenhum.</para>
  /// </summary>
  /// <param name="provider">Provider cadastrado no Portal, quando houver.</param>
  /// <param name="preferredModelName">Modelo pedido explicitamente pela chamada.</param>
  private string ResolveChatModel(AiProvider? provider = null, string? preferredModelName = null)
  {
    if (!string.IsNullOrWhiteSpace(preferredModelName))
      return preferredModelName.Trim();

    var fromProvider = provider?.Models.FirstOrDefault(m => m.IsDefault)?.Name
                       ?? provider?.Models.FirstOrDefault()?.Name;
    if (!string.IsNullOrWhiteSpace(fromProvider))
      return fromProvider;

    return string.IsNullOrWhiteSpace(_settings.ChatModel) ? "gpt-4o-mini" : _settings.ChatModel;
  }

  private string ResolveEmbeddingModel()
    => string.IsNullOrWhiteSpace(_settings.EmbeddingModel)
      ? "text-embedding-3-large"
      : _settings.EmbeddingModel;

  public static bool IsUsableApiKey(string? apiKey)
  {
    if (string.IsNullOrWhiteSpace(apiKey))
      return false;

    var normalized = apiKey.Trim();

    if (normalized.Length < 20)
      return false;

    if (normalized.Contains("YOUR_", StringComparison.OrdinalIgnoreCase) ||
        normalized.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) ||
        normalized.Contains("INVALID", StringComparison.OrdinalIgnoreCase))
      return false;

    if (normalized.StartsWith("sk-ant-", StringComparison.OrdinalIgnoreCase))
      return false;

    return normalized.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) ||
           normalized.StartsWith("sess-", StringComparison.OrdinalIgnoreCase) ||
           normalized.StartsWith("org-", StringComparison.OrdinalIgnoreCase);
  }
}
