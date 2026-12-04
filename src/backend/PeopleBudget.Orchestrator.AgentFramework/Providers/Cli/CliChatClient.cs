using PeopleBudget.Orchestrator.Domain.Catalogs;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;

namespace PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;

/// <summary>
/// IChatClient que embrulha uma CLI de agente (claude/codex/gemini/copilot)
/// via ICliSessionManager (PTY one-shot). E o ponto de unificacao 100% MAF:
/// para o resto do pipeline a CLI e um modelo como outro qualquer.
///
/// Nivel 2 (RIC-66): havendo <see cref="ICliConversationStore"/> e ferramenta que saiba
/// retomar sessao, os steps de uma MESMA execucao correm dentro de uma conversa so — o
/// primeiro abre, os demais retomam mandando apenas o que mudou. Sem store, ou em ferramenta
/// sem retomada, cada chamada volta a ser um spawn one-shot com o prompt inteiro.
///
///   - ChatOptions.Tools NAO e suportado — a CLI usa o ecossistema dela;
///     tools presentes geram warning (ponte MCP e evolucao futura);
///   - tokens/custo saem do envelope JSON quando a ferramenta o emite.
/// Os hooks HTTP start-step/end-step continuam funcionando — independem da rota.
/// </summary>
public sealed class CliChatClient : IChatClient
{
  private readonly ICliSessionManager _sessions;
  private readonly CliToolDefinition _profile;
  private readonly string _workingDirectory;
  private readonly string _sessionTag;

  /// <summary>Orcamento que resta para esta execucao, repassado a CLI como teto da invocacao
  /// (RIC-257). Null quando nao ha teto configurado.</summary>
  private readonly decimal? _maxBudgetUsd;
  private readonly string? _preamble;
  private readonly string? _model;
  private readonly string? _apiKey;
  private readonly CliAgentResources? _resources;
  private readonly ILogger? _logger;
  private readonly IAuditLogService? _audit;

  private readonly Shared.Hooks.CliExecutionRole? _role;
  private readonly ICliConversationStore? _conversations;

  public CliChatClient(
    ICliSessionManager sessions,
    CliToolDefinition profile,
    string workingDirectory,
    string sessionTag,
    string? preamble = null,
    ILogger? logger = null,
    IAuditLogService? audit = null,
    string? model = null,
    Shared.Hooks.CliExecutionRole? role = null,
    ICliConversationStore? conversations = null,
    decimal? maxBudgetUsd = null,
    string? apiKey = null,
    CliAgentResources? resources = null)
  {
    _model = model;
    _apiKey = apiKey;
    _resources = resources;
    _sessions = sessions;
    _profile = profile;
    _workingDirectory = workingDirectory;
    _sessionTag = sessionTag;
    _maxBudgetUsd = maxBudgetUsd;
    _preamble = preamble;
    _logger = logger;
    _audit = audit;
    _role = role;
    _conversations = conversations;
  }

  /// <summary>
  /// Consumo MEDIDO da ultima chamada, quando a CLI o reportou (RIC-227, Frente 5). Este
  /// cliente e criado por requisicao pelo <c>ChatClientRouter</c>, entao "ultima" e "a desta
  /// execucao" — e por isso o valor nao depende do que o runtime do MAF resolva propagar.
  /// </summary>
  public CliUsage? LastUsage { get; private set; }

  public async Task<ChatResponse> GetResponseAsync(
    IEnumerable<ChatMessage> messages,
    ChatOptions? options = null,
    CancellationToken cancellationToken = default)
  {
    var materialized = messages as IList<ChatMessage> ?? messages.ToList();

    var preamble = _preamble;
    var resources = _resources;
    if (_profile.ToolName == "kiro")
    {
      var instructions = string.Join("\n\n", new[] { _resources?.Instructions, _preamble, options?.Instructions }
        .Concat(materialized.Where(message => message.Role == ChatRole.System).Select(message => message.Text))
        .Where(text => !string.IsNullOrWhiteSpace(text)));
      resources = new(instructions, _resources?.Skills ?? [], _resources?.AllowedTools);
      materialized = materialized.Where(message => message.Role != ChatRole.System).ToList();
      options = new ChatOptions { Tools = options?.Tools };
      preamble = null;
    }
    using var launch = new CliProviderLaunchScope(_profile.ToolName, _sessionTag, _apiKey, resources);
    var result = CanContinueConversation()
      ? await RunInConversationAsync(materialized, options, cancellationToken, preamble)
      : await RunOneShotAsync(materialized, options, cancellationToken, preamble);

    return BuildResponse(result);
  }

  /// <summary>
  /// A execucao pode correr numa conversa continua? Exige as duas pontas: memoria de conversa
  /// injetada e ferramenta com retomada VERIFICADA. Faltando qualquer uma, o caminho e o spawn
  /// one-shot de sempre — chutar suporte trocaria um prompt grande por um step morto.
  /// </summary>
  private bool CanContinueConversation()
    => _conversations is not null && _sessions.SupportsSessionResume(_profile.ToolName);

  /// <summary>
  /// Turno dentro da conversa da execucao (RIC-66). Abre a sessao no primeiro step e retoma
  /// nos seguintes, mandando so os blocos que a conversa ainda nao viu.
  ///
  /// <para>Retomada que falha NAO derruba o step: a sessao e estado local e volatil da
  /// ferramenta — expira, o store dela pode ser limpo — e perder a sessao no meio do workflow
  /// nao pode custar a execucao inteira. Uma vez so, a conversa e esquecida e o turno refaz o
  /// caminho antigo com o prompt completo. E o mesmo degrade do
  /// <c>ChannelAwarePromptCompletion</c>.</para>
  ///
  /// <para>O degrade so vale para turno RETOMADO. Falha ao ABRIR a conversa e falha de
  /// verdade: o prompt ja era o completo, e repeti-lo apenas pagaria a conta duas vezes para
  /// receber o mesmo erro.</para>
  /// </summary>
  private async Task<CliRunResult> RunInConversationAsync(
    IList<ChatMessage> messages,
    ChatOptions? options,
    CancellationToken cancellationToken,
    string? preamble)
  {
    var restored = _profile.ToolName == "kiro" && _conversations is IDurableCliConversations durable
      ? await durable.RestoreAsync(_sessionTag, _workingDirectory, cancellationToken) : default;
    var conversation = restored.Conversation ?? _conversations!.NextTurn(_sessionTag, _profile.ToolName);
    var delivered = restored.Parts ?? (conversation.IsNew
      ? Array.Empty<string>()
      : _conversations!.DeliveredParts(conversation.Id));

    var turn = CliPromptRenderer.RenderTurn(messages, options, preamble, delivered);

    _logger?.LogInformation(
      "CliChatClient({Tool}): turno de conversa sessionTag={Tag} conversa={Conversation} nova={IsNew} "
      + "cwd={Cwd} promptLen={Len} blocosReaproveitados={Reused}",
      _profile.ToolName, _sessionTag, conversation.Id, conversation.IsNew, _workingDirectory,
      turn.Text.Length, delivered.Count);

    CliRunResult? result = null;
    Exception? failure = null;

    try
    {
      result = await _sessions.RunConversationTurnAsync(
        _sessionTag, _profile.ToolName, turn.Text, _workingDirectory, conversation,
        cancellationToken, _model, _role, _maxBudgetUsd);
    }
    catch (Exception ex) when (ex is not OperationCanceledException && !conversation.IsNew && _profile.ToolName != "kiro")
    {
      failure = ex;
    }

    if (result is not null)
      await AuditExecutionAsync(turn.Text, result.ExitCode, result.Output, cancellationToken);

    if (result?.StoppedAtTurnLimit is { } turnLimit)
      throw new CliTurnLimitException(_profile.ToolName, turnLimit);

    if (conversation.IsNew)
    {
      if (result is null || result.ExitCode != 0)
        throw new CliChatException(
          _profile.ToolName, result?.ExitCode ?? -1, result?.Output ?? string.Empty);

      await RecordDeliveredAsync(conversation, turn.Parts, cancellationToken);
      return result;
    }

    if (result is { ExitCode: 0 } && !string.IsNullOrWhiteSpace(result.Output))
    {
      await RecordDeliveredAsync(conversation, turn.Parts, cancellationToken);
      return result;
    }

    if (_profile.ToolName == "kiro")
      throw new CliChatException("kiro", result?.ExitCode is > 0 ? result.ExitCode : -1,
        result?.Output ?? "Retomada Kiro sem resposta final. Requer decisao humana; tarefa nao foi repetida.");

    _logger?.LogWarning(
      failure,
      "CliChatClient({Tool}): retomada da conversa {Conversation} nao produziu saida utilizavel "
      + "(exitCode={ExitCode}); reabrindo a sessao com o prompt completo.",
      _profile.ToolName, conversation.Id, result?.ExitCode);

    _conversations!.Forget(_sessionTag, _profile.ToolName);

    return await RunOneShotAsync(messages, options, cancellationToken, preamble);
  }

  private async Task RecordDeliveredAsync(CliConversation conversation, IReadOnlyCollection<string> parts, CancellationToken ct)
  {
    if (_profile.ToolName == "kiro" && _conversations is IDurableCliConversations durable)
      await durable.SaveDeliveredAsync(_sessionTag, _workingDirectory, parts, ct);
    else _conversations!.RecordDelivered(conversation.Id, parts);
  }

  /// <summary>Spawn one-shot com o prompt inteiro: caminho de sempre e destino do degrade.</summary>
  private async Task<CliRunResult> RunOneShotAsync(
    IList<ChatMessage> messages,
    ChatOptions? options,
    CancellationToken cancellationToken,
    string? preamble)
  {
    var prompt = CliPromptRenderer.Render(messages, options, preamble);

    _logger?.LogInformation(
      "CliChatClient({Tool}): spawn one-shot sessionTag={Tag} cwd={Cwd} promptLen={Len}",
      _profile.ToolName, _sessionTag, _workingDirectory, prompt.Length);

    var result = await _sessions.RunToCompletionAsync(
      _sessionTag, _profile.ToolName, prompt, _workingDirectory, cancellationToken, _model, _role,
      maxBudgetUsd: _maxBudgetUsd);

    await AuditExecutionAsync(prompt, result.ExitCode, result.Output, cancellationToken);

    if (result.StoppedAtTurnLimit is { } turnLimit)
      throw new CliTurnLimitException(_profile.ToolName, turnLimit);

    if (result.ExitCode != 0)
      throw new CliChatException(_profile.ToolName, result.ExitCode, result.Output);

    return result;
  }

  private ChatResponse BuildResponse(CliRunResult result)
  {
    LastUsage = result.Usage;

    return new ChatResponse(new ChatMessage(ChatRole.Assistant, result.Output.Trim()))
    {
      ResponseId = result.ProviderSessionId ?? result.SessionId,
      ModelId = _profile.ToolName,
      Usage = result.Usage is null ? null : new UsageDetails
      {
        InputTokenCount = result.Usage.InputTokens + result.Usage.CacheReadTokens + result.Usage.CacheCreationTokens,
        OutputTokenCount = result.Usage.OutputTokens,
        TotalTokenCount = result.Usage.TotalTokens
      }
    };
  }

  public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
    IEnumerable<ChatMessage> messages,
    ChatOptions? options = null,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
  {
    var response = await GetResponseAsync(messages, options, cancellationToken);
    yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text);
  }

  /// <summary>Registra a execucao da CLI na trilha de auditoria (channel=cli)
  /// com prompt/saida/erro. Ator = system (execucoes sao do orquestrador).
  /// Falhas de auditoria sao ignoradas pelo proprio servico.</summary>
  private async Task AuditExecutionAsync(string prompt, int exitCode, string output, CancellationToken ct)
  {
    if (_audit is null) return;

    var details = new Dictionary<string, string>
    {
      ["tool"] = _profile.ToolName,
      ["sessionTag"] = _sessionTag,
      ["exitCode"] = exitCode.ToString(),
    };
    if (_profile.ToolName == "kiro" && CliProviderLaunchScope.Current is { Resources: { } resources } launch)
    {
      details["instructionHash"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(resources.Instructions)));
      details["authorizedSkills"] = string.Join(",", resources.Skills.Select(skill => skill.Name));
      if (launch.PreparedContext is { } prepared) details["contextFingerprint"] = prepared.Fingerprint;
    }

    var ok = exitCode == 0;
    await _audit.RecordCliAsync(
      AuditAction.CliExecution,
      "system",
      "system@orchestrator",
      prompt,
      output,
      ok ? null : $"CLI '{_profile.ToolName}' terminou com exit code {exitCode}.",
      ok ? AuditResult.Success : AuditResult.Failure,
      details,
      ct);
  }

  public object? GetService(Type serviceType, object? serviceKey = null) =>
    serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

  public void Dispose()
  {
  }
}

/// <summary>
/// A CLI foi encerrada pelo orquestrador por passar do teto de voltas de uma invocacao
/// (RIC-271). Tipo proprio, e nao <see cref="CliChatException"/>, porque o tratamento e oposto:
/// falha comum de CLI pode valer nova tentativa; estouro de voltas nao, e quem decide isso la em
/// cima precisa distinguir um do outro sem ler a mensagem.
/// </summary>
public sealed class CliTurnLimitException(string toolName, int limit)
  : InvalidOperationException(
    $"CLI '{toolName}' passou do teto de {limit} voltas numa unica invocacao e foi encerrada pelo "
    + "orquestrador (Cli:MaxTurnsPerStep). O step nao sera repetido: com o mesmo prompt e o mesmo "
    + "ambiente, a nova tentativa pagaria as mesmas voltas de novo.")
{
  public string ToolName { get; } = toolName;
  public int Limit { get; } = limit;
}

/// <summary>
/// Falha de uma CLI. A mensagem carrega A CAUSA que a ferramenta escreveu, nao so o codigo de
/// saida (RIC-227, Frente 8).
///
/// <para>Antes dizia apenas "terminou com exit code 1" — e era isso que ficava gravado como
/// motivo da falha da execucao. Em 03/08 a causa real (<c>Model "gpt-4o-mini" is not
/// available</c>) existia na saida capturada e foi descartada: o operador via um numero, tres
/// tentativas identicas e nenhuma pista do que fazer.</para>
/// </summary>
public sealed class CliChatException(string toolName, int exitCode, string output)
  : InvalidOperationException(BuildMessage(toolName, exitCode, output))
{
  private const int MaxReasonChars = 400;

  public string ToolName { get; } = toolName;
  public int ExitCode { get; } = exitCode;
  public string Output { get; } = output;

  /// <summary>Junta o codigo de saida com o que a ferramenta de fato disse.</summary>
  private static string BuildMessage(string toolName, int exitCode, string output)
  {
    var reason = LastMeaningfulLines(output);

    return string.IsNullOrWhiteSpace(reason)
      ? $"CLI '{toolName}' terminou com exit code {exitCode} e sem saida — nao ha causa registrada."
      : $"CLI '{toolName}' terminou com exit code {exitCode}: {reason}";
  }

  /// <summary>
  /// Ultimas linhas com conteudo, ja sem sequencias de terminal. As CLIs escrevem o erro no
  /// fim; pegar o inicio traria banner e versao.
  /// </summary>
  private static string LastMeaningfulLines(string output)
  {
    var cleaned = Shared.Text.TerminalText.Strip(output);
    if (string.IsNullOrWhiteSpace(cleaned))
      return string.Empty;

    var lines = cleaned
      .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
      .TakeLast(3)
      .ToArray();

    var reason = string.Join(" | ", lines);

    return reason.Length <= MaxReasonChars ? reason : reason[..MaxReasonChars] + "...";
  }
}
