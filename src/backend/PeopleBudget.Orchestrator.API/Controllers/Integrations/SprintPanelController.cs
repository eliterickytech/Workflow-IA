using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SprintPanel;

namespace PeopleBudget.Orchestrator.API.Controllers.Integrations;

/// <summary>
/// Painel Jira. Leitura ao vivo do board com a credencial do usuario da sessao —
/// nao ha espelho no Mongo, entao o estado da credencial faz parte da resposta.
/// </summary>
[Authorize]
[ApiController]
[Route("api/sprint-panel")]
public class SprintPanelController : ControllerBase
{
  private readonly IMediator _mediator;
  public SprintPanelController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// GET /api/sprint-panel
  /// KPIs, fluxo por status do board, ritmo da sprint e retrabalho, tudo agregado.
  /// Sem sprint nem datas, devolve a sprint corrente.
  /// </summary>
  [HttpGet]
  public async Task<ActionResult<SprintPanelDto>> Get(
    [FromQuery] string projectId,
    [FromQuery] string? sprint,
    [FromQuery] DateOnly? startDate,
    [FromQuery] DateOnly? endDate,
    [FromQuery] bool onlyMine = false,
    [FromQuery] string? team = null,
    CancellationToken ct = default)
  {
    if (!Guid.TryParse(projectId, out var project))
      return BadRequest(new { message = "projectId invalido." });

    var mode = startDate is not null && endDate is not null
      ? ESprintPanelFilterMode.DateRange
      : !string.IsNullOrWhiteSpace(sprint)
        ? ESprintPanelFilterMode.NamedSprint
        : ESprintPanelFilterMode.CurrentSprint;

    var query = new GetSprintPanelQuery(
      User.GetUserId() ?? string.Empty, project, mode, sprint, startDate, endDate, onlyMine, team);

    return await ReadTrackerAsync(query, ct);
  }

  /// <summary>
  /// GET /api/sprint-panel/sprints
  /// Sprints dos boards do time para o seletor, da mais recente para a mais antiga.
  /// </summary>
  [HttpGet("sprints")]
  public async Task<ActionResult<IReadOnlyList<SprintPanelSprintOptionDto>>> Sprints(
    [FromQuery] string projectId, [FromQuery] string? team = null, CancellationToken ct = default)
  {
    if (!Guid.TryParse(projectId, out var project))
      return BadRequest(new { message = "projectId invalido." });

    return await ReadTrackerAsync(
      new GetSprintOptionsQuery(User.GetUserId() ?? string.Empty, project, team), ct);
  }

  /// <summary>
  /// GET /api/sprint-panel/teams
  /// Times do filtro do cabecalho, na ordem configurada.
  /// </summary>
  [HttpGet("teams")]
  public async Task<ActionResult<IReadOnlyList<SprintPanelTeamDto>>> Teams(
    [FromQuery] string projectId, CancellationToken ct = default)
  {
    if (!Guid.TryParse(projectId, out var project))
      return BadRequest(new { message = "projectId invalido." });

    return Ok(await _mediator.Send(new GetSprintPanelTeamsQuery(project), ct));
  }

  /// <summary>
  /// GET /api/sprint-panel/issue-history?projectId=&amp;keys=A-1,A-2
  /// Responsavel anterior das issues, lido do changelog do Jira.
  /// Endpoint proprio porque o changelog e caro: a tabela carrega sem ele e o
  /// preenche quando o usuario pede.
  /// </summary>
  [HttpGet("issue-history")]
  public async Task<ActionResult<IReadOnlyDictionary<string, SprintPanelIssueHistoryDto>>> IssueHistory(
    [FromQuery] string projectId,
    [FromQuery] string? keys,
    CancellationToken ct = default)
  {
    if (!Guid.TryParse(projectId, out var project))
      return BadRequest(new { message = "projectId invalido." });

    var issueKeys = (keys ?? string.Empty)
      .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    if (issueKeys.Length == 0)
      return Ok(new Dictionary<string, SprintPanelIssueHistoryDto>());

    var query = new GetIssueHistoryQuery(
      User.GetUserId() ?? string.Empty, project, issueKeys);

    return await ReadTrackerAsync(query, ct);
  }

  private async Task<ActionResult<T>> ReadTrackerAsync<T>(IRequest<T> query, CancellationToken ct)
  {
    try
    {
      return Ok(await _mediator.Send(query, ct));
    }
    catch (TrackerCredentialException ex)
    {
      return StatusCode(
        StatusCodes.Status424FailedDependency,
        new { code = "TRACKER_TOKEN_EXPIRED", message = ex.Message, expired = ex.Expired });
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
      return StatusCode(StatusCodes.Status504GatewayTimeout, new
      {
        code = "TRACKER_TIMEOUT",
        message = "O Jira demorou para responder. Verifique sua conexao com o Jira e tente Atualizar novamente."
      });
    }
    catch (HttpRequestException)
    {
      return StatusCode(StatusCodes.Status502BadGateway, new
      {
        code = "TRACKER_UNAVAILABLE",
        message = "Nao foi possivel conectar ao Jira. Verifique sua conexao e tente Atualizar novamente."
      });
    }
  }
}
