using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Preflight;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Preflight;

/// <summary>
/// Instala um pre-requisito de forma USER-SCOPED (sem admin) a partir do comando do
/// catalogo `prerequisites`, resolve os placeholders de path, cria o diretorio de
/// destino e persiste o PATH do usuario. Nao eleva privilegio.
/// </summary>
public interface IInstallerService
{
  Task<InstallResultDto> InstallAsync(string prerequisiteKey, CancellationToken ct = default);
}
