using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Queries.DevOps;

namespace PeopleBudget.Orchestrator.API.Controllers.Integrations;

[Authorize]
[ApiController]
[Route("api/devops")]
public class DevOpsController : ControllerBase
{
  private readonly IMediator _mediator;
  public DevOpsController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// GET /api/devops/pr-context/{repo}
  /// Contexto de PR (organization/project/targetBranch/repoName/prTemplateName) de um
  /// subprojeto, resolvido do banco (RIC-160). Substitui o que a skill git-pr-open lia de
  /// projects.azureDevOps/prTemplates no config.json. 404 quando o repo nao casa subprojeto.
  /// </summary>
  [HttpGet("pr-context/{repo}")]
  public async Task<ActionResult<PrContextDto>> GetPrContext(string repo, CancellationToken ct)
  {
    var dto = await _mediator.Send(new GetPrContextByRepoQuery(repo), ct);
    return dto is null
      ? NotFound(new { message = $"Subprojeto '{repo}' nao encontrado." })
      : Ok(dto);
  }

  /// <summary>
  /// GET /api/devops/pull-requests?repo=&amp;sourceBranch=
  /// PRs (ativos, concluidos e abandonados) de uma branch de origem, consultados no Azure Repos
  /// com o PAT do usuario autenticado, lido do banco. Usado pelo gate de entrega do harness
  /// (ma-hooks), que nunca le PAT. Sempre 200: o campo <c>status</c> diz se a lista e confiavel
  /// (<c>ok</c>) ou por que a consulta nao foi possivel.
  /// </summary>
  [HttpGet("pull-requests")]
  public async Task<ActionResult<PullRequestsBySourceDto>> GetPullRequests(
    [FromQuery] string repo, [FromQuery] string sourceBranch, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(repo) || string.IsNullOrWhiteSpace(sourceBranch))
      return BadRequest(new { message = "Informe repo e sourceBranch." });
    return Ok(await _mediator.Send(new GetPullRequestsBySourceBranchQuery(repo, sourceBranch), ct));
  }
}
