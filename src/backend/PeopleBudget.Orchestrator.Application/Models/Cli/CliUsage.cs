using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;

namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Consumo MEDIDO de uma execucao de CLI, quando a ferramenta o reporta (RIC-227, Frente 5 /
/// RIC-65). Nao confundir com a estimativa por tamanho de string: aqui os numeros vem da propria
/// CLI, incluindo os tokens de cache, que sao justamente os que a estimativa nao enxerga.
/// </summary>
/// <param name="InputTokens">Tokens de entrada cobrados nesta execucao.</param>
/// <param name="OutputTokens">Tokens gerados.</param>
/// <param name="CacheReadTokens">Tokens lidos do cache de prompt.</param>
/// <param name="CacheCreationTokens">Tokens gravados no cache de prompt.</param>
/// <param name="CostUsd">Custo em dolares reportado pela ferramenta.</param>
/// <param name="Turns">
/// Voltas do loop agentico dentro desta execucao — quantas vezes a CLI leu, pensou e agiu antes
/// de responder (RIC-232).
///
/// <para>E a variavel que explica a conta. A execucao DRHOPERACAO-53 gastou 10,2 milhoes de
/// tokens para produzir 12,5 mil caracteres; o prompt montado, mesmo inflado, explica 44 mil
/// tokens. O resto e o historico sendo reenviado a cada volta, e o custo cresce com o QUADRADO
/// desse numero.</para>
///
/// <para><b>Nulo significa nao medido, nunca zero.</b> Zero seria uma medida — "nao deu volta
/// nenhuma" — que e impossivel para um step que produziu saida. Hoje so a CLI com envelope JSON
/// reporta; as demais gravam nulo, e isso precisa continuar legivel como ausencia.</para>
/// </param>
/// <param name="ApiDurationMs">
/// Tempo gasto FALANDO com o modelo, separado do tempo total da execucao.
///
/// <para>Responde uma pergunta que hoje nao tem resposta: dos 18 minutos de um agente, quanto foi
/// o modelo pensando e quanto foi ferramenta local rodando. Sao dois problemas distintos, com
/// solucoes distintas, e sem separa-los a otimizacao seguinte e chute.</para>
/// </param>
public sealed record CliUsage(
  long InputTokens,
  long OutputTokens,
  long CacheReadTokens,
  long CacheCreationTokens,
  decimal CostUsd,
  int? Turns = null,
  long? ApiDurationMs = null)
{
  /// <summary>Soma de tudo que foi cobrado — e o numero comparavel a estimativa antiga.</summary>
  public long TotalTokens => InputTokens + OutputTokens + CacheReadTokens + CacheCreationTokens;
}

/// <summary>Resultado de uma execucao one-shot de CLI: codigo de saida +
/// stdout/stderr concatenados (acumulados durante toda a execucao). <paramref name="Usage"/>
/// vem preenchido quando a ferramenta reporta consumo; null significa "nao medido", e o
/// chamador cai na estimativa. <paramref name="StoppedAtTurnLimit"/> vem preenchido quando o
/// orquestrador encerrou o processo por passar do teto de voltas (RIC-271): a saida e parcial e
/// o step nao deve ser repetido.</summary>
public sealed record CliRunResult(
  string SessionId,
  int ExitCode,
  string Output,
  TimeSpan Duration,
  CliUsage? Usage = null,
  int? StoppedAtTurnLimit = null,
  string? ProviderSessionId = null,
  decimal? ProviderCredits = null);

/// <summary>
/// Conversa continua de CLI. <paramref name="Id"/> e um UUID que o ORQUESTRADOR gera e
/// impoe a ferramenta — copilot e claude aceitam receber o id de uma sessao nova
/// (<c>--session-id</c>), entao nao e preciso capturar id nenhum da saida nem trocar o
/// parsing por JSON.
/// </summary>
/// <param name="IsNew">
/// Primeiro turno da conversa. Decide entre criar a sessao com este id e retomar a que ja
/// existe — no claude sao flags diferentes (<c>--session-id</c> x <c>--resume</c>).
/// </param>
public sealed record CliConversation(Guid Id, bool IsNew);

/// <summary>
/// Identificacao de uma sessao de CLI. <c>ActivityId</c> e string porque o
/// <c>ICliSessionManager</c> nao interpreta o valor — sessoes de login usam uma
/// tag sintetica (<c>login:claude</c>) em vez de um Guid de atividade.
/// </summary>
public sealed record CliSessionInfo(
  string SessionId,
  string ActivityId,
  string CliTool,
  DateTime StartedAt);
