namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Configuracao da politica de account lockout (carregada de appsettings:Lockout).
///
/// Politica em 2 niveis:
///   - Curto: ShortFailureThreshold falhas em ShortWindowMinutes -> bloqueia ShortLockMinutes
///   - Longo: LongFailureThreshold falhas em LongWindowMinutes -> bloqueia LongLockMinutes
///
/// Senha correta NAO zera contador: o servico sempre olha a janela de falhas
/// e a ultima acao account_unlocked. Defesa em profundidade contra ataques
/// que alternam senhas reais/falsas.
/// </summary>
public class LockoutOptions
{
  public bool Enabled { get; set; } = true;

  public int ShortFailureThreshold { get; set; } = 5;
  public int ShortWindowMinutes { get; set; } = 15;
  public int ShortLockMinutes { get; set; } = 30;

  public int LongFailureThreshold { get; set; } = 10;
  public int LongWindowMinutes { get; set; } = 60;
  public int LongLockMinutes { get; set; } = 1440;
}
