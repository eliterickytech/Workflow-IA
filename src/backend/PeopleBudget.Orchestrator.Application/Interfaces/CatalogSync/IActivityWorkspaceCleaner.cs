using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
namespace PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;

/// <summary>
/// RIC-179: remocao das raizes projetadas (.ai/ e data/) do CWD de um subprojeto,
/// apos os 3 gates da Activity liberarem a limpeza. E o unico residuo do antigo
/// IActivityProjector - a projecao em si virou run OnActivity do motor.
/// </summary>
public interface IActivityWorkspaceCleaner
{
  void CleanRoots(string subProjectRootPath);
}
