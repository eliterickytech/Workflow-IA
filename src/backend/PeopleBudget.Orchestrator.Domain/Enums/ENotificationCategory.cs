namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Categoria semantica de uma notificacao (RIC-96). Define a severidade/tom da
/// mensagem exibida no sino do Portal Admin, guiando icone e cor no frontend.
/// Persistida como string (convencao global de enums).
/// </summary>
public enum ENotificationCategory
{
  /// <summary>Informativo neutro (default).</summary>
  Info = 1,

  /// <summary>Operacao concluida com sucesso (ex.: atividade finalizada).</summary>
  Success = 2,

  /// <summary>Alerta que exige atencao mas nao e falha (ex.: budget alto).</summary>
  Warning = 3,

  /// <summary>Falha/erro (ex.: execucao falhou).</summary>
  Error = 4
}
