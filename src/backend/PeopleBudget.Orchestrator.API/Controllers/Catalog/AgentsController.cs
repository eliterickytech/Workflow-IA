using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Agents;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Agents;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class AgentsController : ControllerBase
{
  private readonly IMediator _mediator;

  public AgentsController(IMediator mediator) => _mediator = mediator;

  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<AgentDto>>> List([FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ListAgentsQuery(projectGuid));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<AgentDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetAgentByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<AgentDto>> Create([FromBody] CreateAgentRequest request)
  {
    var result = await _mediator.Send(new CreateAgentCommand(request, GetActorId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<AgentDto>> Update(string id, [FromBody] UpdateAgentRequest request)
  {
    var result = await _mediator.Send(new UpdateAgentCommand(id, request, GetActorId()));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<AgentDto>> Deactivate(string id)
  {
    var result = await _mediator.Send(new DeactivateAgentCommand(id));
    return Ok(result);
  }

  [HttpPost("{id}/instructions")]
  public async Task<ActionResult<AgentDto>> AddInstruction(string id, [FromBody] AddInstructionRequest request)
  {
    var result = await _mediator.Send(new AddInstructionCommand(id, request));
    return Ok(result);
  }

  [HttpPost("{id}/skills")]
  public async Task<ActionResult<AgentDto>> AssignSkill(string id, [FromBody] AssignSkillRequest request)
  {
    var result = await _mediator.Send(new AssignSkillCommand(id, request));
    return Ok(result);
  }

  [HttpDelete("{id}/skills/{agentSkillId}")]
  public async Task<ActionResult<AgentDto>> RemoveSkill(string id, string agentSkillId)
  {
    var result = await _mediator.Send(new RemoveAgentSkillCommand(id, agentSkillId));
    return Ok(result);
  }

  [HttpDelete("{id}/instructions/{instructionId}")]
  public async Task<ActionResult<AgentDto>> RemoveInstruction(string id, string instructionId)
  {
    var result = await _mediator.Send(new RemoveAgentInstructionCommand(id, instructionId));
    return Ok(result);
  }

  [HttpPost("{id}/tools")]
  public async Task<ActionResult<AgentDto>> AssignTool(string id, [FromBody] AssignToolToAgentRequest request)
  {
    var result = await _mediator.Send(new AssignToolToAgentCommand(id, request));
    return Ok(result);
  }

  [HttpDelete("{id}/tools/{toolId}")]
  public async Task<ActionResult<AgentDto>> RemoveTool(string id, string toolId)
  {
    var result = await _mediator.Send(new RemoveAgentToolCommand(id, toolId));
    return Ok(result);
  }

  [HttpPut("{id}/outputs")]
  public async Task<ActionResult<AgentDto>> ReplaceOutputs(string id, [FromBody] ReplaceAgentOutputsRequest request)
  {
    var result = await _mediator.Send(new ReplaceAgentOutputsCommand(id, request, GetActorId()));
    return Ok(result);
  }

  [HttpPut("{id}/fields")]
  public async Task<ActionResult<AgentDto>> ReplaceFields(string id, [FromBody] ReplaceAgentFieldsRequest request)
  {
    var result = await _mediator.Send(new ReplaceAgentFieldsCommand(id, request, GetActorId()));
    return Ok(result);
  }

  [HttpPut("{id}/knowledge-scopes")]
  public async Task<ActionResult<AgentDto>> ReplaceKnowledgeScopes(string id, [FromBody] ReplaceAgentKnowledgeScopesRequest request)
  {
    var result = await _mediator.Send(new ReplaceAgentKnowledgeScopesCommand(id, request, GetActorId()));
    return Ok(result);
  }

  /// <summary>Secoes da forma de prompt com o dado atual do agente (RIC-213).
  /// <c>usesForm=false</c> = agente ainda no formato antigo, sem edicao por secao.</summary>
  [HttpGet("{id}/prompt-sections")]
  public async Task<ActionResult<AgentPromptSectionsDto>> GetPromptSections(string id)
  {
    var result = await _mediator.Send(new GetAgentPromptSectionsQuery(id));
    return Ok(result);
  }

  /// <summary>Grava UMA secao dos dados do agente e devolve a lista atualizada.</summary>
  [HttpPut("{id}/prompt-sections/{sectionKey}")]
  public async Task<ActionResult<AgentPromptSectionsDto>> UpdatePromptSection(
    string id,
    string sectionKey,
    [FromBody] UpdateAgentPromptSectionRequest request)
  {
    var result = await _mediator.Send(
      new UpdateAgentPromptSectionCommand(id, sectionKey, request.Content));
    return Ok(result);
  }

  /// <summary>Preview do texto final montado a partir da forma + dados.</summary>
  [HttpGet("{id}/rendered-prompt")]
  public async Task<ActionResult<AgentRenderedPromptDto>> GetRenderedPrompt(string id)
  {
    var result = await _mediator.Send(new GetAgentRenderedPromptQuery(id));
    return Ok(result);
  }
}
