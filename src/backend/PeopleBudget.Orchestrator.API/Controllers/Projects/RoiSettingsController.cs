using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Configuration;
using PeopleBudget.Orchestrator.Application.Queries.Roi;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

/// <summary>GET/PUT /api/admin/roi-settings — configuracao de ROI do PROJETO do
/// usuario (claim `projectId`). Persistida em `project_settings.roi` (ver M090),
/// com fallback para o RoiOptions do appsettings quando o projeto ainda nao
/// configurou.</summary>
[Authorize]
[ApiController]
[Route("api/admin/roi-settings")]
public class RoiSettingsController : ControllerBase
{
  private readonly IMediator _mediator;

  public RoiSettingsController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<RoiSettingsDto>> Get(CancellationToken ct)
  {
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    return Ok(await _mediator.Send(new GetRoiSettingsQuery(projectId), ct));
  }

  [HttpPut]
  public async Task<ActionResult<RoiSettingsDto>> Update([FromBody] UpdateRoiSettingsRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      var actor = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;
      return Ok(await _mediator.Send(new UpdateRoiSettingsCommand(request, actor, projectId), ct));
    }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  private bool IsAdmin() => User.IsAdmin();

  private bool TryGetProjectId(out Guid projectId)
    => Guid.TryParse(User.GetProjectId(), out projectId);
}
