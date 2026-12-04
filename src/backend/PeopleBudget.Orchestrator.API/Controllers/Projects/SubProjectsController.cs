using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.SubProjects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SubProjects;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SubProjectsController : ControllerBase
{
  private readonly IMediator _mediator;

  public SubProjectsController(IMediator mediator) => _mediator = mediator;

  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<SubProjectDto>>> List([FromQuery] string? projectId = null)
  {
    var result = await _mediator.Send(new ListSubProjectsQuery(projectId));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<SubProjectDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetSubProjectByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<SubProjectDto>> Create([FromBody] CreateSubProjectRequest request)
  {
    var result = await _mediator.Send(new CreateSubProjectCommand(request, GetActorId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<SubProjectDto>> Update(string id, [FromBody] UpdateSubProjectRequest request)
  {
    var result = await _mediator.Send(new UpdateSubProjectCommand(id, request, GetActorId()));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<SubProjectDto>> Deactivate(string id)
  {
    var result = await _mediator.Send(new DeactivateSubProjectCommand(id));
    return Ok(result);
  }

  /// <summary>PUT /api/subprojects/{id}/default — elege este subprojeto como o padrao
  /// do projeto (RIC-218). E dele que sai o caminho quando nada e escolhido. O
  /// aggregate garante exatamente um padrao e recusa eleger subprojeto inativo.</summary>
  [HttpPut("{id}/default")]
  public async Task<ActionResult<SubProjectDto>> SetDefault(string id)
    => Ok(await _mediator.Send(new SetDefaultSubProjectCommand(id)));

  [HttpPut("{id}/stack-key")]
  public async Task<ActionResult<SubProjectDto>> SetStackKey(string id, [FromBody] SetSubProjectStackKeyRequest request)
  {
    var result = await _mediator.Send(new SetSubProjectStackKeyCommand(id, request));
    return Ok(result);
  }

  [HttpPost("{id}/instructions")]
  public async Task<ActionResult<SubProjectDto>> AddInstruction(string id, [FromBody] AddSubProjectInstructionRequest request)
  {
    var result = await _mediator.Send(new AddSubProjectInstructionCommand(id, request));
    return Ok(result);
  }

  [HttpPut("{id}/instructions/{instructionId}")]
  public async Task<ActionResult<SubProjectDto>> UpdateInstruction(string id, string instructionId, [FromBody] UpdateSubProjectInstructionRequest request)
  {
    var result = await _mediator.Send(new UpdateSubProjectInstructionCommand(id, instructionId, request));
    return Ok(result);
  }

  [HttpDelete("{id}/instructions/{instructionId}")]
  public async Task<ActionResult<SubProjectDto>> RemoveInstruction(string id, string instructionId)
  {
    var result = await _mediator.Send(new RemoveSubProjectInstructionCommand(id, instructionId));
    return Ok(result);
  }

  [HttpPatch("{id}/instructions/reorder")]
  public async Task<ActionResult<SubProjectDto>> ReorderInstructions(string id, [FromBody] ReorderSubProjectInstructionsRequest request)
  {
    var result = await _mediator.Send(new ReorderSubProjectInstructionsCommand(id, request));
    return Ok(result);
  }

  [HttpPost("{id}/diagrams")]
  public async Task<ActionResult<SubProjectDto>> AddDiagram(string id, [FromBody] AddSubProjectDiagramRequest request)
  {
    var result = await _mediator.Send(new AddSubProjectDiagramCommand(id, request));
    return Ok(result);
  }

  [HttpPut("{id}/diagrams/{diagramId}")]
  public async Task<ActionResult<SubProjectDto>> UpdateDiagram(string id, string diagramId, [FromBody] UpdateSubProjectDiagramRequest request)
  {
    var result = await _mediator.Send(new UpdateSubProjectDiagramCommand(id, diagramId, request));
    return Ok(result);
  }

  [HttpDelete("{id}/diagrams/{diagramId}")]
  public async Task<ActionResult<SubProjectDto>> RemoveDiagram(string id, string diagramId)
  {
    var result = await _mediator.Send(new RemoveSubProjectDiagramCommand(id, diagramId));
    return Ok(result);
  }
}
