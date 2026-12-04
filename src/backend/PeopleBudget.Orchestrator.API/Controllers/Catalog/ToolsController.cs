using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Tools;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Tools;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

/// <summary>
/// Catalogo standalone de tools (colecao tools). Fonte unica das tools que os
/// agentes podem usar; agents.tools[].toolId referencia este catalogo. O Portal
/// Admin lista, cadastra e edita tools por aqui.
/// </summary>
[Authorize]
[ApiController]
[Route("api/tools")]
public class ToolsController : ControllerBase
{
  private readonly IMediator _mediator;

  public ToolsController(IMediator mediator) => _mediator = mediator;

  /// <summary>Guid (CSUUID) do usuario autenticado — users._id, gravado em createdBy/updatedBy.</summary>
  private Guid CurrentUserId() =>
    Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ToolDto>>> List([FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ListToolsQuery(projectGuid));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<ToolDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetToolByIdQuery(id));
    return Ok(result);
  }

  /// <summary>Quem invocou a tool pelo gateway MCP nos ultimos <paramref name="days"/> dias
  /// (auditoria <c>mcp tool call</c>), no escopo de projeto da sessao. Meramente informativo.</summary>
  [HttpGet("{id}/invokers")]
  public async Task<ActionResult<ToolInvokersDto>> Invokers(
    string id,
    [FromQuery] string? projectId = null,
    [FromQuery] int days = GetToolInvokersQueryHandler.DefaultDays)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new GetToolInvokersQuery(id, projectGuid, days));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<ToolDto>> Create([FromBody] CreateToolRequest request)
  {
    var result = await _mediator.Send(new CreateToolCommand(request, CurrentUserId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<ToolDto>> Update(string id, [FromBody] UpdateToolRequest request)
  {
    var result = await _mediator.Send(new UpdateToolCommand(id, request, CurrentUserId()));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Deactivate(string id)
  {
    await _mediator.Send(new DeactivateToolCommand(id, CurrentUserId()));
    return NoContent();
  }
}
