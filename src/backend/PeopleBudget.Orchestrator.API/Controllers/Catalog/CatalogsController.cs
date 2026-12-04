using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Catalogs;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

/// <summary>
/// Endpoints de catalogos read-only seedados via migrations. Servem para
/// popular dropdowns/badges do Portal Admin sem dependencia de hardcode no
/// frontend.
/// </summary>
[Authorize]
[ApiController]
[Route("api")]
public class CatalogsController : ControllerBase
{
  private readonly IMediator _mediator;

  public CatalogsController(IMediator mediator) => _mediator = mediator;

  /// <summary>GET /api/execution-statuses — lista os 7 status catalogados
  /// (Pendente/Em andamento/Concluida/...) ordenados por `order` com `id`,
  /// `name`, `color`, `description`. FK: `executions.statusId`.</summary>
  [HttpGet("execution-statuses")]
  public async Task<ActionResult<IReadOnlyList<CatalogItemDto>>> ListExecutionStatuses(CancellationToken ct)
  {
    var result = await _mediator.Send(new ListExecutionStatusesQuery(), ct);
    return Ok(result);
  }
}
