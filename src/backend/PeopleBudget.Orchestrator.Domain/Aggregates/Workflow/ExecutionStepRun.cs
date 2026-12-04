using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Step driven pelo hook Python (track_activity.py). Mutavel: comeca como
/// "iniciado" e e atualizado quando termina ou quando ocorre uma retentativa.
/// Distinto de <see cref="ExecutionStepResult"/> que registra resultado MAF.
/// </summary>
public class ExecutionStepRun
{
  /// <summary>Identidade do step run. Mapeado para `_id` no Mongo (convencao).</summary>
  public Guid Id { get; set; }

  /// <summary>FK para `agents._id`. Null se o nome enviado pelo hook nao
  /// corresponde a nenhum agente cadastrado (caso em que <see cref="AgentName"/>
  /// preserva o que o operador passou).</summary>
  public Guid? AgentId { get; set; }

  /// <summary>Nome canonico do agente (PascalCase) quando resolvido, ou o
  /// valor literal enviado pelo hook quando nao. Denormalizado para
  /// visualizacao rapida sem lookup.</summary>
  public string AgentName { get; set; } = string.Empty;
  public int StepOrder { get; set; }

  /// <summary>
  /// Turno dentro de um step de mesa redonda (1..N), quando este stepRun e um turno e nao
  /// o step inteiro. Null nos stepRuns comuns.
  ///
  /// <para>Substitui o sufixo decimal que a ordem carregava (2.01, 2.02, ...) para o turno
  /// cair sob a etapa que o contem. Ordem de step e inteira; a granularidade do turno e
  /// outra dimensao e vive em campo proprio — assim a timeline agrupa por
  /// <see cref="StepOrder"/> e ordena os turnos por este campo, sem ninguem precisar
  /// decodificar casas decimais.</para>
  /// </summary>
  public int? TurnIndex { get; set; }

  public DateTime StartedAt { get; set; }
  public DateTime? EndedAt { get; set; }
  public int? DurationSeconds { get; set; }
  public int Retries { get; set; }
  public string? OutputSummary { get; set; }
  public string? LastRetryReason { get; set; }
  public int TokensUsed { get; set; }
  public decimal CostUsd { get; set; }

  /// <summary>
  /// Se <see cref="CostUsd"/> veio da ferramenta (RIC-271). Falso: a CLI nao informou dolar e o
  /// custo gravado e zero por desconhecimento, nao por gratuidade; a UI mostra "nao reportado".
  /// Nulo nos registros anteriores a este campo e nos que chegam pela API de tracking, que nao
  /// dizem de onde veio o numero.
  /// </summary>
  public bool? CostReported { get; set; }

  /// <summary>
  /// Tokens ESTIMADOS por tamanho de texto (<c>(prompt + saida) / 4</c>), e nao medidos: a rota
  /// nao devolveu consumo. A UI mostra "~" ou "estimado". Falso nos registros antigos.
  /// </summary>
  public bool TokensEstimated { get; set; }

  /// <summary>
  /// A ferramenta nao expoe consumo para esta etapa: <see cref="TokensUsed"/> fica zero por
  /// desconhecimento, nao por gasto nulo, e a UI mostra "nao medido", nunca 0. Falso nos
  /// registros antigos.
  /// </summary>
  public bool TokensNotMeasured { get; set; }

  /// <summary>
  /// De onde veio o consumo: <c>claude-transcript</c>, <c>codex-rollout</c>, <c>gemini-chat</c>,
  /// <c>copilot-session-state</c> (harness), <c>cli:claude</c>, <c>api:openai</c> (Portal) ou
  /// <c>estimativa</c>. Nulo nos registros antigos.
  /// </summary>
  public string? UsageSource { get; set; }

  /// <summary>Tokens de entrada NAO cacheados. Nulo quando a fonte nao separa.</summary>
  public long? InputTokens { get; set; }

  /// <summary>Tokens gerados (inclui raciocinio). Nulo quando a fonte nao separa.</summary>
  public long? OutputTokens { get; set; }

  /// <summary>Tokens lidos do cache de prompt. Nulo quando a fonte nao separa.</summary>
  public long? CacheReadTokens { get; set; }

  /// <summary>Tokens gravados no cache de prompt. Nulo quando a fonte nao separa.</summary>
  public long? CacheWriteTokens { get; set; }

  /// <summary>
  /// Voltas de conversa que o provedor gastou NESTA etapa (RIC-257).
  ///
  /// <para>Existe porque tokens e custo agregados nao dizem ONDE o gasto nasce: uma etapa
  /// de US$ 28 pode ser uma volta enorme ou noventa voltas pequenas, e o conserto de cada
  /// caso e oposto. O agregado <c>ExecutionStep</c> ja registrava as voltas; o registro de
  /// execucao, que e o que a timeline mostra, nao — entao a informacao existia e nao chegava
  /// a quem precisava dela.</para>
  ///
  /// <para>Nulo quando o provedor nao informa (canal de chat, agente externo). Registros
  /// antigos desserializam em null.</para>
  /// </summary>
  public int? Turns { get; set; }

  /// <summary>Tempo que o provedor passou atendendo esta etapa, em milissegundos. Separa
  /// espera de API de espera humana: uma etapa de 37 minutos com 4 minutos de API estava
  /// parada em outra coisa. Nulo quando o provedor nao informa.</summary>
  public long? ApiDurationMs { get; set; }

  /// <summary>Falha (RIC-132, F-01): true quando este step ainda estava aberto
  /// no momento em que a execucao FALHOU (por excecao ou interrupcao). Sem isso o
  /// step herdaria so o EndedAt do fechamento e apareceria como "Concluida" na
  /// timeline. Registros antigos desserializam em false.</summary>
  public bool Failed { get; set; }

  /// <summary>Etapa que o fluxo NAO percorreu porque uma rota o levou por outro
  /// caminho (RIC-227). Distinta de concluida e de falha: nada rodou aqui. O motivo
  /// do desvio fica em <see cref="OutputSummary"/>. Registros antigos desserializam
  /// em false.</summary>
  public bool IsSkipped { get; set; }

  /// <summary>FK para `projects.subProjects[]._id` (Worker/Management/UI/Library/...).
  /// Setado pelo hook quando o agente sabe em qual subprojeto esta tocando
  /// (Architect declara, Devs implementam). Null quando subprojeto nao se aplica
  /// ao step (ex.: Mesa Redonda discussao, Branch Setup geral).</summary>
  public Guid? SubProjectId { get; set; }

  /// <summary>Nome do subprojeto denormalizado (Worker, Management, UI...).</summary>
  public string? SubProjectName { get; set; }

  /// <summary>Modo de execucao do step: "Cli" (claude.exe/codex/copilot via PTY),
  /// "Maf" (Microsoft Agent Framework, runtime .NET), "Chat" (chat humano direto).
  /// Null para registros antigos sem essa informacao.</summary>
  public string? ExecutionMode { get; set; }
}

/// <summary>
/// Step planejado do workflow, fotografado na execucao no registro (snapshot do
/// `workflows.steps[]`). Da o esqueleto da timeline antes de existir qualquer
/// stepRun. <see cref="Order"/> ja vem normalizada para decimal (35 -> 3.5) para
/// casar com o <see cref="ExecutionStepRun.StepOrder"/> dos runs.
/// </summary>
