namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>Estrategia de verificacao de autenticacao/funcionalidade de uma CLI
/// no preflight. Persistido como string no Mongo (nome do enum).</summary>
public enum EPrerequisiteAuthProbe
{
  /// <summary>Nao se aplica (itens de runtime nao autenticam).</summary>
  None = 0,

  /// <summary>CLI expoe subcomando de status (exit 0 = autenticado). Ex.: claude, codex.</summary>
  Status = 1,

  /// <summary>CLI nao expoe status; confirma funcional rodando um prompt trivial
  /// (smoke test). Ex.: copilot, gemini.</summary>
  Smoke = 2
}
