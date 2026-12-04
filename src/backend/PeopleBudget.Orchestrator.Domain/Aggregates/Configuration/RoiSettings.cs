namespace PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

/// <summary>Configuracao de ROI, embutida em <see cref="ProjectSettings"/> como
/// <c>roi</c> (por projeto). Antes era um singleton global (`roi_settings`
/// `_id="default"`); na M090 virou secao de `project_settings`. Fornece
/// HourlyRate + baseline de horas manuais por workflow ao calculo de ROI do
/// dashboard, com fallback para o RoiOptions do appsettings quando ausente.</summary>
public class RoiSettings
{
  /// <summary>Valor/hora do dev (USD).</summary>
  public decimal HourlyRateUsd { get; set; } = 50m;

  /// <summary>Baseline de horas manuais por workflow. Chave = nome do workflow
  /// case-insensitive (basic/middle/sdd-simple).</summary>
  public Dictionary<string, decimal> ManualHoursPerWorkflow { get; set; } = new();

  public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
  public Guid? UpdatedBy { get; set; }
}
