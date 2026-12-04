namespace PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;

/// <summary>Regra de interpretacao do story point, embutida em
/// <see cref="ProjectSettings"/> como <c>rule.estimation</c> (por projeto).
/// Define o que o valor de "Estimate" de uma Activity significa de fato:
/// pontos (Fibonacci), horas ou dias. Ex.: "1 ponto = 8 horas" ou "1 ponto = 1
/// dia". Deixou de ser um documento proprio (singleton `estimation_rules`) na
/// M089 — agora e uma secao dentro de `project_settings`.
/// </summary>
public class EstimationRule
{
  /// <summary>Unidade do story point. Valores aceitos: "points", "hours", "days".
  /// `points` = pontos puros (Fibonacci, sem conversao);
  /// `hours` = cada ponto vale <see cref="HoursPerPoint"/> horas;
  /// `days`  = cada ponto vale <see cref="DaysPerPoint"/> dias.</summary>
  public string Unit { get; set; } = "days";

  /// <summary>Horas por ponto (usado quando Unit="hours"). Default 8 (1 dia util).</summary>
  public decimal HoursPerPoint { get; set; } = 8m;

  /// <summary>Dias por ponto (usado quando Unit="days"). Default 1.</summary>
  public decimal DaysPerPoint { get; set; } = 1m;

  public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
  public Guid? UpdatedBy { get; set; }
}
