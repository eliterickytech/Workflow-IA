namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Quando uma familia de catalogo e projetada (ADR-001, RIC-176). Complementa
/// <see cref="ESyncDirection"/>: direcao diz para onde, o gatilho diz quando.
/// </summary>
public enum ESyncTrigger
{
  /// <summary>Entra em todo sync do par (usuario, projeto).</summary>
  Always = 0,

  /// <summary>So quando ha atividade com CWD de subprojeto (RIC-148).</summary>
  OnActivity = 1,

  /// <summary>Nunca vai a disco; injetado na montagem do prompt pelo orquestrador.</summary>
  RuntimeOnly = 2
}
