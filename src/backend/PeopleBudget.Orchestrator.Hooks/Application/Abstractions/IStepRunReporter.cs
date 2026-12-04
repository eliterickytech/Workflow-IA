namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Acumulado de uma etapa conduzida pela CLI, no formato de
/// <c>PUT /api/executions/{id}/step-runs</c>. Sempre o TOTAL ate agora: o servidor grava com
/// semantica de set, entao reenviar o mesmo acumulado nao duplica nada.
/// </summary>
/// <param name="AgentName">Harness, o agente ativo ou o tipo do subagente.</param>
/// <param name="StepOrder">Ordem da etapa: a sessao do harness dentro da execucao (1, 2...).</param>
/// <param name="TurnIndex">Subagente dentro da sessao (1, 2...); nulo na sessao principal.</param>
/// <param name="StartedAt">Primeiro instante do transcript; nulo quando nao ha transcript.</param>
/// <param name="EndedAt">Ultimo instante do transcript, ou agora.</param>
/// <param name="TokensUsed">Soma dos quatro contadores de tokens; zero sem transcript.</param>
/// <param name="Turns">Mensagens do assistente; nulo sem transcript.</param>
/// <param name="OutputSummary">Ferramentas usadas, ex.: "Read x12, Bash x5".</param>
/// <param name="TokensNotMeasured">A CLI nao expoe consumo desta sessao: tokens desconhecidos, nunca zero.</param>
/// <param name="UsageSource">Arquivo lido: claude-transcript, codex-rollout, gemini-chat ou copilot-session-state.</param>
/// <param name="ApiDurationMs">Tempo de API, quando a CLI grava.</param>
/// <param name="InputTokens">Entrada nao cacheada.</param>
/// <param name="OutputTokens">Saida, com raciocinio.</param>
/// <param name="CacheReadTokens">Lidos do cache.</param>
/// <param name="CacheWriteTokens">Gravados no cache.</param>
public sealed record ExternalStepRunReport(
  string AgentName,
  int StepOrder,
  int? TurnIndex,
  DateTimeOffset? StartedAt,
  DateTimeOffset EndedAt,
  long TokensUsed,
  int? Turns,
  string? OutputSummary,
  bool TokensNotMeasured = false,
  string? UsageSource = null,
  long? ApiDurationMs = null,
  long? InputTokens = null,
  long? OutputTokens = null,
  long? CacheReadTokens = null,
  long? CacheWriteTokens = null);

/// <summary>
/// Porta de envio da etapa para a API do orquestrador. Contrato: NUNCA lanca; devolve false em
/// qualquer falha (sem token, API fora, timeout, 4xx/5xx).
/// </summary>
public interface IStepRunReporter
{
  /// <summary>Envia o acumulado da etapa.</summary>
  /// <param name="executionId">Execucao ativa.</param>
  /// <param name="report">Acumulado da etapa.</param>
  /// <returns>True quando a API gravou.</returns>
  bool Report(string executionId, ExternalStepRunReport report);
}

/// <summary>
/// Numera as sessoes do harness dentro de uma execucao (1, 2...). A mesma ISSUE pode ser
/// conduzida por varias sessoes da CLI (retomada no dia seguinte, outra janela); cada uma vira
/// uma etapa propria, e sem a numeracao a segunda sobrescreveria o acumulado da primeira.
/// </summary>
public interface IUsageSessionRegistry
{
  /// <summary>Ordem da sessao na execucao, atribuida na primeira vez e estavel depois. Nunca lanca.</summary>
  /// <param name="executionId">Execucao ativa.</param>
  /// <param name="sessionKey">Chave da sessao da CLI.</param>
  int OrdinalOf(string executionId, string sessionKey);

  /// <summary>
  /// Guarda de onde ler o consumo desta sessao (id e arquivo da CLI), para o
  /// <c>end-activity</c> conseguir ler e enviar o acumulado sem estar dentro de um hook. Nunca lanca.
  /// </summary>
  /// <param name="executionId">Execucao ativa.</param>
  /// <param name="sessionKey">Chave da sessao da CLI.</param>
  /// <param name="sessionId">Id da sessao como a CLI informou.</param>
  /// <param name="transcriptPath">Arquivo da sessao, quando o payload informa.</param>
  void RememberSource(string executionId, string sessionKey, string? sessionId, string? transcriptPath) { }

  /// <summary>Sessoes conhecidas da execucao, com a ordem e o arquivo de cada uma. Nunca lanca.</summary>
  /// <param name="executionId">Execucao.</param>
  IReadOnlyList<UsageSessionSource> SourcesOf(string executionId) => [];
}

/// <summary>Sessao do harness numa execucao: ordem da etapa e de onde ler o consumo.</summary>
/// <param name="SessionKey">Chave da sessao.</param>
/// <param name="Ordinal">Ordem da etapa (1, 2...).</param>
/// <param name="SessionId">Id da sessao como a CLI informou.</param>
/// <param name="TranscriptPath">Arquivo da sessao, quando conhecido.</param>
public sealed record UsageSessionSource(string SessionKey, int Ordinal, string? SessionId, string? TranscriptPath);
