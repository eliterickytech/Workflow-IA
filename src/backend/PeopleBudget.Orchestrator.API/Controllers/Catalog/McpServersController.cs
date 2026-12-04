using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Commands.McpCatalog;
using PeopleBudget.Orchestrator.Application.Queries.McpCatalog;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

[Authorize]
[ApiController]
[Route("api/mcp/servers")]
public class McpServersController : ControllerBase
{
  private readonly IMediator _mediator;

  public McpServersController(IMediator mediator) => _mediator = mediator;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<McpServerDto>>> List([FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new ListMcpServersQuery(projectGuid)));
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<McpServerDto>> GetById(string id)
    => Ok(await _mediator.Send(new GetMcpServerByIdQuery(id)));

  [HttpGet("implementations")]
  public IActionResult Implementations([FromServices] INativeMcpToolHost host)
    => Ok(host.Tools.Select(t => t.ConnectorKey ?? "orchestrator").Distinct().OrderBy(k => k)
      .Select(key => new { key, command = key == "orchestrator" ? INativeMcpToolHost.NativeMarker : NativeMcpConnector.Command(key),
        transport = "StreamableHttp", serverUrl = "/mcp" }));

  [HttpPost]
  public async Task<ActionResult<McpServerDto>> Create([FromBody] CreateMcpServerRequest request)
  {
    var result = await _mediator.Send(new CreateMcpServerCommand(request));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<McpServerDto>> Update(string id, [FromBody] UpdateMcpServerRequest request)
    => Ok(await _mediator.Send(new UpdateMcpServerCommand(id, request)));

  /// <summary>
  /// POST /api/mcp/servers/{id}/activate
  /// Habilita o servidor: handshake `tools/list` reconcilia as tools cadastradas
  /// e sincroniza o catalogo `tools` antes de ativar (RIC-62/D3).
  /// </summary>
  [HttpPost("{id}/activate")]
  public async Task<ActionResult<McpServerDto>> Activate(string id)
  {
    var callerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
    var actorId = Guid.TryParse(callerId, out var parsed) ? parsed : Guid.Empty;
    return Ok(await _mediator.Send(new ActivateMcpServerCommand(id, actorId)));
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<McpServerDto>> Deactivate(string id)
    => Ok(await _mediator.Send(new DeactivateMcpServerCommand(id)));

  [HttpPost("{id}/tools")]
  public async Task<ActionResult<McpServerDto>> AddTool(string id, [FromBody] AddMcpToolRequest request)
    => Ok(await _mediator.Send(new AddMcpToolCommand(id, request)));

  [HttpDelete("{id}/tools/{toolId}")]
  public async Task<ActionResult<McpServerDto>> RemoveTool(string id, string toolId)
    => Ok(await _mediator.Send(new RemoveMcpToolCommand(id, toolId)));

  [HttpPatch("{id}/tools/{toolId}")]
  public async Task<ActionResult<McpServerDto>> SetToolEnabled(
    string id, string toolId, [FromBody] SetMcpToolEnabledRequest request)
    => Ok(await _mediator.Send(new SetMcpToolEnabledCommand(id, toolId, request.IsEnabled)));
}
