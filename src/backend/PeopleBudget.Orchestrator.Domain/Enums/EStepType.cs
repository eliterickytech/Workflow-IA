namespace PeopleBudget.Orchestrator.Domain.Enums;

public enum EStepType
{
  Normal = 0,
  GroupChat = 1,
  ConditionalRoute = 2,

  /// <summary>No de convergencia (fan-in): espera os ramos abertos por uma
  /// bifurcacao anterior e funde os envelopes num so antes de seguir. Nao
  /// executa agente.</summary>
  Join = 3
}
