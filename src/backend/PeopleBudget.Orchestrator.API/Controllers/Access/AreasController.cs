using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Areas;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

/// <summary><c>[Authorize]</c> na classe por defesa em profundidade (RIC-188):
/// qualquer action nova nasce autenticada; a resolucao publica de slug e a UNICA
/// excecao, anotada com <c>[AllowAnonymous]</c> e com anti-enumeracao.</summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class AreasController : ControllerBase
{
  private readonly IMediator _mediator;

  public AreasController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// Resolve a Area (Project) pelo slug publico da URL (`/workflow/{slug}`).
  /// Publico (AllowAnonymous). Anti-enumeracao: slug inexistente OU area inativa
  /// retornam o mesmo 404 generico, sem revelar quais areas existem (RIC-78).
  /// </summary>
  [AllowAnonymous]
  [HttpGet("{slug}")]
  public async Task<ActionResult<AreaContextDto>> ResolveBySlug(string slug, CancellationToken ct)
  {
    var area = await _mediator.Send(new ResolveAreaBySlugQuery(slug), ct);
    if (area is null) return NotFound();
    return Ok(area);
  }
}
