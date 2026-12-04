namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Modo de execucao do sincronizador de catalogos (RIC-63).</summary>
public enum ECatalogSyncMode
{
  /// <summary>So classifica e reporta; nao escreve nada.</summary>
  DryRun = 0,

  /// <summary>Aplica import/export conforme o three-way (com resolucoes).</summary>
  Apply = 1,

  /// <summary>Remove os orfaos marcados como pending-removal (acao explicita, RIC-176).</summary>
  Prune = 2,

  /// <summary>Carga inicial (RIC-191): o arquivo vence toda divergencia em TODAS as
  /// familias Always, independente da direcao declarada. Nunca remove nada. Uso
  /// unico: popular um banco vazio/incompleto a partir do disco.</summary>
  Seed = 3
}
