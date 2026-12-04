using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Activities;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>Corpo de POST /api/harness/activities.</summary>
public record StartHarnessActivityRequest(string IssueKey);

/// <summary>
/// Atividade conduzida pela sessao do harness (CLI ou chat do editor). A sessao informa so a
/// ISSUE: a API le a issue no Jira com a credencial do usuario, cadastra a atividade no projeto
/// ativo com o workflow Harness e abre a execucao conduzida pela CLI. Encerrar e o
/// <c>PUT /api/executions/{id}/complete</c> de sempre.
/// </summary>
[Authorize]
[ApiController]
[Route("api/harness/activities")]
public class HarnessActivitiesController : ControllerBase
{
  private readonly IMediator _mediator;

  public HarnessActivitiesController(IMediator mediator) => _mediator = mediator;

  [HttpPost]
  public async Task<ActionResult<HarnessActivityDto>> Start([FromBody] StartHarnessActivityRequest request, CancellationToken ct)
  {
    if (!Guid.TryParse(User.GetUserId(), out var userId))
      return Unauthorized();
    if (!Guid.TryParse(User.GetProjectId(), out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    if (string.IsNullOrWhiteSpace(request.IssueKey))
      return BadRequest(new { message = "Informe a ISSUE." });

    try
    {
      return Ok(await _mediator.Send(
        new StartHarnessActivityCommand(request.IssueKey.Trim(), projectId, userId, User.GetEmail()), ct));
    }
    catch (DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }
}
