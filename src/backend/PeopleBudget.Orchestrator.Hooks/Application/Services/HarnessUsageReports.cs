using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Application.Services;

/// <summary>
/// Monta o acumulado de uma sessao do harness a partir do arquivo da CLI, para o hook
/// <c>usage_tracker</c> e para o <c>end-activity</c> mandarem a MESMA etapa, com o mesmo criterio.
///
/// <para>Tres saidas possiveis, nunca uma estimativa:</para>
/// <list type="bullet">
/// <item>Consumo medido: tokens, quebra, voltas, ferramentas e a fonte lida.</item>
/// <item>"Nao medido": nao ha arquivo da sessao, ou ele ainda nao traz consumo. Tokens desconhecidos,
/// gravados com o marcador, e nao como zero.</item>
/// <item>Nulo: o arquivo foi informado mas nao pode ser lido. Nada e enviado, para nao apagar com
/// zero o acumulado bom ja gravado.</item>
/// </list>
/// </summary>
/// <param name="locator">Acha o arquivo da sessao pelo id quando o payload nao traz o caminho.</param>
/// <param name="clock">Relogio; nulo usa o do sistema.</param>
public sealed class HarnessUsageReports(CliSessionLocator? locator = null, Func<DateTimeOffset>? clock = null)
{
  /// <summary>Resumo da etapa quando nao ha arquivo da sessao.</summary>
  public const string NoTranscriptSummary =
    "Nao medido: a CLI nao informou o arquivo da sessao e ele nao foi achado pelo id.";

  /// <summary>Resumo da etapa quando o arquivo existe mas ainda nao traz consumo.</summary>
  public const string NoUsageYetSummary =
    "Nao medido: o arquivo da sessao ainda nao registra consumo.";

  private readonly CliSessionLocator _locator = locator ?? new CliSessionLocator();
  private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.UtcNow);

  /// <summary>Acumulado da sessao principal, sem as linhas de subagente.</summary>
  /// <param name="agent">Agente da etapa.</param>
  /// <param name="ordinal">Ordem da sessao na execucao.</param>
  /// <param name="transcriptPath">Arquivo informado pelo payload.</param>
  /// <param name="sessionId">Id da sessao da CLI.</param>
  public ExternalStepRunReport? Main(string agent, int ordinal, string? transcriptPath, string? sessionId)
  {
    var path = _locator.Locate(transcriptPath, sessionId);
    if (path is null) return NotMeasured(agent, ordinal, NoTranscriptSummary, null);

    var usage = CliTranscriptReader.ReadFile(path, skipSidechain: true);
    if (usage is null) return null;

    return usage.Measured
      ? FromUsage(agent, ordinal, null, usage)
      : NotMeasured(agent, ordinal, usage.ToolSummary() is { } tools ? $"{NoUsageYetSummary} {tools}" : NoUsageYetSummary, usage.Source);
  }

  /// <summary>Acumulado de um subagente pelo transcript proprio dele; nulo sem esse transcript.</summary>
  /// <param name="agent">Tipo do subagente.</param>
  /// <param name="ordinal">Ordem da sessao na execucao.</param>
  /// <param name="turnIndex">Posicao do subagente na sessao.</param>
  /// <param name="agentTranscriptPath">Transcript do subagente.</param>
  public ExternalStepRunReport? Subagent(string agent, int ordinal, int turnIndex, string? agentTranscriptPath)
  {
    if (string.IsNullOrWhiteSpace(agentTranscriptPath)) return null;
    var usage = CliTranscriptReader.ReadFile(agentTranscriptPath, skipSidechain: false);
    return usage is null || !usage.Measured ? null : FromUsage(agent, ordinal, turnIndex, usage);
  }

  private ExternalStepRunReport NotMeasured(string agent, int ordinal, string summary, string? source)
    => new(agent, ordinal, null, null, _clock(), 0, null, summary, TokensNotMeasured: true, UsageSource: source);

  private ExternalStepRunReport FromUsage(string agent, int ordinal, int? turnIndex, TranscriptUsage usage)
    => new(
      agent,
      ordinal,
      turnIndex,
      usage.FirstTimestamp,
      usage.LastTimestamp ?? _clock(),
      usage.TotalTokens,
      usage.Turns,
      usage.ToolSummary(),
      TokensNotMeasured: false,
      UsageSource: usage.Source,
      ApiDurationMs: usage.ApiDurationMs,
      InputTokens: usage.InputTokens,
      OutputTokens: usage.OutputTokens,
      CacheReadTokens: usage.CacheReadTokens,
      CacheWriteTokens: usage.CacheCreationTokens);
}
