using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Workflows;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class WorkflowsController : ControllerBase
{
  private readonly IMediator _mediator;

  public WorkflowsController(IMediator mediator) => _mediator = mediator;

  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<WorkflowDto>>> List(
    [FromQuery] string? type = null,
    [FromQuery] string? context = null,
    [FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ListWorkflowsQuery(type, context, projectGuid));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<WorkflowDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetWorkflowByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<WorkflowDto>> Create([FromBody] CreateWorkflowRequest request)
  {
    var result = await _mediator.Send(new CreateWorkflowCommand(request, GetActorId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<WorkflowDto>> Update(string id, [FromBody] UpdateWorkflowRequest request)
  {
    var result = await _mediator.Send(new UpdateWorkflowCommand(id, request));
    return Ok(result);
  }

  /// <summary>Save-graph atomico: substitui TODO o grafo (steps + arestas) do
  /// workflow. Metadados vao pelo PUT /api/workflows/{id}.</summary>
  [HttpPut("{id}/graph")]
  public async Task<ActionResult<WorkflowDto>> SaveGraph(string id, [FromBody] SaveWorkflowGraphRequest request)
  {
    var result = await _mediator.Send(new SaveWorkflowGraphCommand(id, request));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<WorkflowDto>> Deactivate(string id)
  {
    var result = await _mediator.Send(new DeactivateWorkflowCommand(id));
    return Ok(result);
  }
}
