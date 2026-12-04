namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Porta para o estado da execucao ativa do workflow (implementada na
/// Infrastructure lendo/escrevendo ~/.peoplebudget/active-execution.json,
/// que o ma-hooks track_activity mantem).
/// </summary>
public interface IExecutionState
{
  bool HasActiveExecution { get; }

  /// <summary>ISSUE ativa (issue/activityCode). Null fora de workflow.</summary>
  string? ActiveIssue { get; }

  /// <summary>
  /// Agente do passo em execucao (RIC-227, Frente 13). Null fora de workflow ou quando quem
  /// escreveu o estado ainda nao registrava o papel.
  ///
  /// <para>Sem isso, os guards so conseguiam avaliar O QUE estava sendo feito, nunca QUEM
  /// fazia: a atribuicao de skills ja dizia que so o Arquiteto cria branch, mas nada impedia
  /// outro agente de rodar o comando na mao.</para>
  /// </summary>
  string? ActiveAgent { get; }

  /// <summary>Inicio da execucao ativa (<c>startedAt</c>). Null quando ausente ou ilegivel.</summary>
  DateTimeOffset? StartedAt => null;

  /// <summary>Id da execucao ativa. Null em sessao livre.</summary>
  string? ExecutionId { get; }

  /// <summary>Id da sessao (CLAUDE_SESSION_ID ou o da execucao).</summary>
  string? SessionId { get; }

  /// <summary>currentStepOrder normalizado como string invariante (pode ser
  /// int, decimal 1.11 ou string no JSON). Null se ausente.</summary>
  string? CurrentStepOrder { get; }

  bool CurrentStepOpen { get; }

  /// <summary>readyToClose=true (escrito pelo PO Final / skill workflow-*).</summary>
  bool ReadyToClose { get; }

  /// <summary>Idade do active-execution.json em horas (deteccao de abandono).</summary>
  double? FileAgeHours { get; }

  /// <summary>Flag de dedupe (HOOKS-3) gravada por SetFlag. Null se ausente.</summary>
  string? GetFlag(string key);

  /// <summary>Mescla a flag no active-execution.json (dedupe de lembretes).
  /// False se nao ha execucao ativa ou falha de escrita. As flags sao resetadas
  /// quando o track_activity reescreve o arquivo (troca de step).</summary>
  bool SetFlag(string key, string? value);
}
