using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// Corte por direcao FileToDb (ADR-001 secao 8): roda o sync apenas nas familias
/// cuja verdade e o ARQUIVO (ex.: memory). Util para diagnostico e para importar
/// o que os agentes escreveram em disco sem tocar nas projecoes DbToFile.
/// </summary>
public partial class CatalogSyncController
{
  [HttpPost("file-to-db")]
  public Task<ActionResult<CatalogSyncRunResult>> RunFileToDb(
    [FromBody] RunCatalogSyncRequest request,
    CancellationToken ct)
    => RunScopedAsync(ParseMode(request.Mode), ESyncDirection.FileToDb, ct, request.ProjectId);
}
