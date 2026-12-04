using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.PromptTemplates;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.PromptTemplates;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

/// <summary>
/// Catalogo de prompt templates do orquestrador (colecao prompt_templates).
/// Fonte unica de dados dos prompts dos agentes/steps; o Portal Admin lista,
/// agrupa por categoria (groupBy), abre, cadastra e edita templates por aqui.
/// </summary>
[Authorize]
[ApiController]
[Route("api/prompt-templates")]
public class PromptTemplatesController : ControllerBase
{
  private readonly IMediator _mediator;

  public PromptTemplatesController(IMediator mediator) => _mediator = mediator;

  /// <summary>Guid (CSUUID) do usuario autenticado — users._id, gravado em createdBy/updatedBy.</summary>
  private Guid CurrentUserId() =>
    Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<PromptTemplateDto>>> List([FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ListPromptTemplatesQuery(projectGuid));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<PromptTemplateDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetPromptTemplateByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<PromptTemplateDto>> Create([FromBody] CreatePromptTemplateRequest request)
  {
    var result = await _mediator.Send(new CreatePromptTemplateCommand(request, CurrentUserId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<PromptTemplateDto>> Update(string id, [FromBody] UpdatePromptTemplateRequest request)
  {
    var result = await _mediator.Send(new UpdatePromptTemplateCommand(id, request, CurrentUserId()));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Deactivate(string id)
  {
    await _mediator.Send(new DeactivatePromptTemplateCommand(id, CurrentUserId()));
    return NoContent();
  }
}
