using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Jira;

namespace PeopleBudget.Orchestrator.API.Controllers.Integrations;

[Authorize]
[ApiController]
[Route("api/jira")]
public class JiraController : ControllerBase
{
  private readonly IMediator _mediator;

  public JiraController(IMediator mediator) => _mediator = mediator;

  /// <summary>Busca uma issue do Jira para autopreencher a Nova Atividade.
  /// Erros de configuracao/issue inexistente retornam 422 (DomainError).</summary>
  [HttpGet("issue/{key}")]
  public async Task<ActionResult<JiraIssueDto>> GetIssue(string key)
  {
    var result = await _mediator.Send(new GetJiraIssueQuery(key));
    return Ok(result);
  }
}
