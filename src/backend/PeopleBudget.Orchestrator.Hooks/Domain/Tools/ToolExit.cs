namespace PeopleBudget.Orchestrator.Hooks.Domain.Tools;

/// <summary>
/// Codigos de saida canonicos das tools (paridade com os .py de .ai/_shared/tools).
/// Convencao geral: 0 = sucesso (validadores: pode ter WARN); 1 = erro
/// operacional / reprovacao de validacao; 2 = erro de uso/config/setup.
/// Tools de gate (track_activity) usam codigos adicionais proprios (3/4/9)
/// documentados no seu handler.
/// </summary>
public static class ToolExit
{
  public const int Ok = 0;
  public const int Fail = 1;
  public const int Usage = 2;
}
