using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using DomainUser = PeopleBudget.Orchestrator.Domain.Aggregates.User.User;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using System.Collections.Concurrent;

namespace PeopleBudget.Orchestrator.Infrastructure.LLM;

/// <summary>
/// Implementacao de <see cref="IPromptCompletion"/>: resolve a LLM default do usuario e
/// roteia pelo canal (<see cref="ELlmChannel"/>). ApiKey -> IChatClient (via
/// <see cref="IRagChatClientFactory"/>); Cli -> CLI do PROPRIO provider default (nao mais
/// "claude" fixo), resolvida por <see cref="ICliToolResolver"/>; None -> sem geracao. Se o
/// canal e ApiKey mas nao ha IChatClient resolvivel, tenta a CLI do default como degrade.
/// </summary>
public sealed class ChannelAwarePromptCompletion : IPromptCompletion
{
  private readonly IUserRepository _users;
  private readonly ICliSessionManager _sessions;
  private readonly ICliToolResolver _cliTools;
  private readonly IRagChatClientFactory _chatClientFactory;
  private readonly ILogger<ChannelAwarePromptCompletion> _logger;
  private readonly ICurrentUserService? _currentUser;
  private readonly ConcurrentQueue<ELlmChannel> _usedChannels = new();
  public IReadOnlyList<ELlmChannel> UsedChannels => _usedChannels.ToArray();

  public ChannelAwarePromptCompletion(
    IUserRepository users,
    ICliSessionManager sessions,
    ICliToolResolver cliTools,
    IRagChatClientFactory chatClientFactory,
    ILogger<ChannelAwarePromptCompletion> logger,
    ICurrentUserService? currentUser = null)
  {
    _users = users;
    _sessions = sessions;
    _cliTools = cliTools;
    _chatClientFactory = chatClientFactory;
    _logger = logger;
    _currentUser = currentUser;
  }

  /// <inheritdoc />
  public Task<PromptCompletionResult> CompleteAsync(
    string sessionTag, string workingDirectory, string prompt, string? userIdOrEmail,
    CancellationToken ct = default, bool restrictedScriptSession = false)
    => CompleteAsync(
      sessionTag, workingDirectory, new PromptTurn(prompt), userIdOrEmail, ct, restrictedScriptSession);

  /// <inheritdoc />
  public async Task<PromptCompletionResult> CompleteAsync(
    string sessionTag, string workingDirectory, PromptTurn turn, string? userIdOrEmail,
    CancellationToken ct = default, bool restrictedScriptSession = false)
  {
    var user = await ResolveUserAsync(userIdOrEmail, ct);
    var reference = _currentUser?.ActiveProjectId is { } projectId
      ? user?.MembershipByProject(new ProjectId(projectId))?.LlmProviders
        .FirstOrDefault(r => r.LlmProviderId == user.DefaultLlmProviderId)
      : user?.DefaultLlmProviderRef;
    var channel = reference?.ResolveChannel() ?? ELlmChannel.None;
    var explicitChoice = reference?.PreferredChannel is not null;
    if (explicitChoice && channel == ELlmChannel.None)
      throw new DomainException($"O canal escolhido ({reference!.PreferredChannel}) nao esta pronto. Configure a API key ou autentique a CLI em Configuracao pessoal.");
    if (explicitChoice && channel == ELlmChannel.ApiKey && restrictedScriptSession)
      throw new DomainException("Este modo exige ferramentas da CLI. Selecione CLI no cadastro do provedor para continuar.");

    if (channel == ELlmChannel.ApiKey && !restrictedScriptSession)
    {
      var viaApi = await TryApiAsync(turn.Opening, ct, explicitChoice ? user?.DefaultLlmProviderId?.Value : null);
      if (viaApi is not null)
        return Record(new PromptCompletionResult(ELlmChannel.ApiKey, viaApi));

      if (explicitChoice)
        throw new DomainException("A geracao por API key falhou. Verifique a chave e o modelo. O sistema manteve sua escolha e nao executou a CLI.");

      _logger.LogWarning(
        "PromptCompletion: canal ApiKey mas nenhum IChatClient foi resolvido; tentando a CLI do provider default.");
    }

    if (channel is ELlmChannel.ApiKey or ELlmChannel.Cli && user is not null)
    {
      var viaCli = await TryCliAsync(sessionTag, workingDirectory, turn, user, ct, restrictedScriptSession);
      if (viaCli is not null)
        return Record(viaCli);
      if (explicitChoice)
        throw new DomainException("A CLI nao retornou resposta. Verifique a autenticacao. O sistema manteve sua escolha e nao utilizou a API key.");
    }

    return new PromptCompletionResult(ELlmChannel.None, null);
  }

  private PromptCompletionResult Record(PromptCompletionResult result)
  {
    _usedChannels.Enqueue(result.Channel);
    _logger.LogInformation("PromptCompletion: geracao concluida pelo canal {Channel}.", result.Channel);
    return result;
  }

  private async Task<string?> TryApiAsync(string prompt, CancellationToken ct, Guid? providerId = null)
  {
    try
    {
      var client = providerId is { } id
        ? await _chatClientFactory.ResolveForProviderAsync(id, ct)
        : await _chatClientFactory.ResolveAsync(ct);
      if (client is null)
        return null;

      var response = await client.GetResponseAsync(prompt, cancellationToken: ct);
      return string.IsNullOrWhiteSpace(response.Text) ? null : response.Text;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex, "PromptCompletion: falha na geracao via API.");
      return null;
    }
  }

  /// <summary>
  /// Roda o turno na CLI do provider default. Quando a ferramenta sabe retomar sessao e o
  /// chamador trouxe uma valida, envia apenas <see cref="PromptTurn.Continuation"/>; senao
  /// abre sessao nova com o <see cref="PromptTurn.Opening"/> inteiro.
  ///
  /// A sessao e estado LOCAL e volatil (expira, o store da ferramenta pode ser limpo), por
  /// isso a retomada que volta vazia nao e um erro terminal: cai uma unica vez para o
  /// prompt completo numa sessao nova. Sem esse degrade, perder a sessao no meio da
  /// entrevista mataria o refinamento.
  /// </summary>
  private async Task<PromptCompletionResult?> TryCliAsync(
    string sessionTag, string workingDirectory, PromptTurn turn, DomainUser user, CancellationToken ct,
    bool restrictedScriptSession = false)
  {
    if (user.DefaultLlmProviderId is not { } providerId)
      return null;

    var tool = await _cliTools.ResolveToolNameAsync(providerId, ct);
    if (string.IsNullOrWhiteSpace(tool))
    {
      _logger.LogWarning(
        "PromptCompletion: provider default '{ProviderId}' nao mapeia para nenhuma CLI conhecida.",
        providerId.Value);
      return null;
    }

    using var consultation = sessionTag == "knowledge-qa"
      ? new CliProviderLaunchScope(tool, sessionTag, null, new CliAgentResources(PortalKnowledgeConsultation.Instructions, []))
      : null;

    if (!_sessions.SupportsSessionResume(tool) || restrictedScriptSession)
    {
      var plain = await _sessions.RunToCompletionAsync(
        sessionTag, tool, turn.Opening, workingDirectory, ct,
        restrictedScriptSession: restrictedScriptSession);

      return string.IsNullOrWhiteSpace(plain.Output)
        ? null
        : new PromptCompletionResult(ELlmChannel.Cli, plain.Output);
    }

    var resuming = turn.CliSessionId is not null
      && !string.IsNullOrWhiteSpace(turn.Continuation)
      && string.Equals(turn.CliTool, tool, StringComparison.OrdinalIgnoreCase);

    if (resuming)
    {
      var resumed = await RunTurnAsync(
        sessionTag, tool, turn.Continuation!, workingDirectory,
        new CliConversation(turn.CliSessionId!.Value, IsNew: false), ct);

      if (resumed is not null)
        return resumed;

      _logger.LogWarning(
        "PromptCompletion: retomada da sessao {Session} na CLI '{Tool}' nao produziu saida; " +
        "reabrindo a conversa com o prompt completo.",
        turn.CliSessionId, tool);
    }

    return await RunTurnAsync(
      sessionTag, tool, turn.Opening, workingDirectory,
      new CliConversation(Guid.NewGuid(), IsNew: true), ct);
  }

  private async Task<PromptCompletionResult?> RunTurnAsync(
    string sessionTag, string tool, string prompt, string workingDirectory,
    CliConversation conversation, CancellationToken ct)
  {
    try
    {
      var result = await _sessions.RunConversationTurnAsync(
        sessionTag, tool, prompt, workingDirectory, conversation, ct);

      return string.IsNullOrWhiteSpace(result.Output)
        ? null
        : new PromptCompletionResult(ELlmChannel.Cli, result.Output, conversation.Id, tool);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger.LogWarning(ex,
        "PromptCompletion: turno na CLI '{Tool}' (sessao {Session}, nova={IsNew}) falhou.",
        tool, conversation.Id, conversation.IsNew);
      return null;
    }
  }

  private async Task<DomainUser?> ResolveUserAsync(string? userIdOrEmail, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(userIdOrEmail))
      return null;

    var value = userIdOrEmail.Trim();
    return Guid.TryParse(value, out _)
      ? await _users.GetByIdAsync(UserId.FromString(value), ct)
      : await _users.GetByEmailAsync(value, ct);
  }
}
