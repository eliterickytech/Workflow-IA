namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Como um step <see cref="EStepType.Join"/> decide quando seguir, dada a
/// quantidade de ramos que a bifurcacao a montante abriu.
/// </summary>
public enum EJoinPolicy
{
  /// <summary>Espera todos os ramos esperados chegarem, entao funde e segue.</summary>
  AllOf = 0,

  /// <summary>Segue no primeiro ramo que chega e ignora os demais da mesma
  /// rodada.</summary>
  AnyOf = 1
}
