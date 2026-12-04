using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// Corte por direcao DbToFile (ADR-001 secao 8): roda o sync apenas nas familias
/// cuja verdade e o BANCO (skills, templates, subprojetos). E o botao SYNC da tela
/// de Sincronizacao: reprojeta o conhecimento do Portal para o disco.
/// </summary>
public partial class CatalogSyncController
{
  [HttpPost("db-to-file")]
  public Task<ActionResult<CatalogSyncRunResult>> RunDbToFile(
    [FromBody] RunCatalogSyncRequest request,
    CancellationToken ct)
    => RunScopedAsync(ParseMode(request.Mode), ESyncDirection.DbToFile, ct, request.ProjectId);
}
