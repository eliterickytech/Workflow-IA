using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Configuration;
using PeopleBudget.Orchestrator.Application.Queries.Estimation;
using PeopleBudget.Orchestrator.Application.DTOs;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

/// <summary>GET/PUT /api/admin/estimation-rule — regra de estimativa (unidade do
/// story point) do PROJETO do usuario (claim `projectId`). Persistida em
/// `project_settings.rule.estimation` por projeto (ver M089).</summary>
[Authorize]
[ApiController]
[Route("api/admin/estimation-rule")]
public class EstimationRuleController : ControllerBase
{
  private readonly IMediator _mediator;

  public EstimationRuleController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<EstimationRuleDto>> Get(CancellationToken ct)
  {
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    return Ok(await _mediator.Send(new GetEstimationRuleQuery(projectId), ct));
  }

  [HttpPut]
  public async Task<ActionResult<EstimationRuleDto>> Update(
    [FromBody] UpdateEstimationRuleRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      var actor = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;
      return Ok(await _mediator.Send(new UpdateEstimationRuleCommand(request, actor, projectId), ct));
    }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  private bool IsAdmin()
    => User.IsAdmin();

  private bool TryGetProjectId(out Guid projectId)
    => Guid.TryParse(User.GetProjectId(), out projectId);
}
