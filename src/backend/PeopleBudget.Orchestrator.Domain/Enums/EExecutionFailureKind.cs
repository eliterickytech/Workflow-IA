namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Natureza da falha. Separar interrupcao de infraestrutura de falha de execucao evita que a
/// metrica de falha fique poluida — se as duas se confundem, ninguem confia no numero (RIC-119,
/// RN-02). E campo proprio, e nao prefixo no texto do motivo, justamente para ser filtravel.
/// </summary>
public enum EExecutionFailureKind
{
  /// <summary>Execucao nao falhou.</summary>
  None = 0,

  /// <summary>O workflow falhou executando: erro de etapa, da CLI, de gate rejeitado.</summary>
  Execution = 1,

  /// <summary>
  /// A execucao foi interrompida por infraestrutura (worker reiniciado, processo derrubado) e
  /// encerrada na readocao. NAO e retomada: as etapas aplicam efeito externo (commit, push, PR,
  /// comentario no tracker) e nao ha como saber se a etapa morreu antes ou depois de aplica-lo.
  /// </summary>
  Interrupted = 2,
}
