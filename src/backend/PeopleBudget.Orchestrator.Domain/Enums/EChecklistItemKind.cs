namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Tipo de item do checklist obrigatorio da execucao. Os tipos FIXOS (branch, PR e comentario no
/// tracker) existem em toda execucao com ISSUE; os DINAMICOS vem da ISSUE (criterios de aceite) ou
/// do agente (passos de desenvolvimento, quando a ISSUE nao tem criterios).
/// </summary>
public enum EChecklistItemKind
{
  /// <summary>FIXO: branch da ISSUE criada da base certa (hotfix: master/main; normal: develop/dev).</summary>
  Branch = 1,
  /// <summary>DINAMICO: um criterio de aceite da ISSUE.</summary>
  Criterion = 2,
  /// <summary>DINAMICO: passo de desenvolvimento registrado pelo agente (ISSUE sem criterios).</summary>
  Step = 3,
  /// <summary>DINAMICO: marcador de espera enquanto o agente nao registra os passos. Nunca e marcado;
  /// some quando os passos chegam.</summary>
  AwaitingSteps = 4,
  /// <summary>FIXO: PR com o template do frontend ou do backend para a mesma base da branch.</summary>
  PullRequest = 5,
  /// <summary>FIXO: resumo na ISSUE com o link de cada PR.</summary>
  TrackerComment = 6,
}

/// <summary>De onde vem o item dinamico do checklist.</summary>
public enum EChecklistCriteriaSource
{
  /// <summary>A ISSUE ainda nao foi lida (tracker indisponivel): vale o marcador de passos.</summary>
  Unresolved = 0,
  /// <summary>Criterios de aceite lidos da descricao da ISSUE.</summary>
  Issue = 1,
  /// <summary>ISSUE sem criterios: os passos sao do agente.</summary>
  AgentSteps = 2,
}
