using PeopleBudget.Orchestrator.Application.Interfaces.Materialization;
namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Configuracao do pipeline de materializacao (RIC-148), secao <c>Materialization</c>.
/// <see cref="Enabled"/> liga/desliga toda a materializacao sob demanda; default false
/// ate a validacao end-to-end (T13) — permite mergear o backend com a rede de seguranca
/// das junctions ainda ativa.
/// </summary>
public sealed class MaterializationOptions
{
  public const string SectionName = "Materialization";

  public bool Enabled { get; set; }
}
