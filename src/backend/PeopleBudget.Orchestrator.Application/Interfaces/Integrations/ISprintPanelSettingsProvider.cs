using PeopleBudget.Orchestrator.Application.Models.Integrations;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Integrations;

/// <summary>Le a configuracao do painel para um projeto.</summary>
public interface ISprintPanelSettingsProvider
{
  Task<SprintPanelSettings> GetAsync(Guid projectId, CancellationToken ct = default);
}
