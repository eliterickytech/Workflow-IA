using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Dashboard;
using PeopleBudget.Orchestrator.Application.Queries.Executions;

namespace PeopleBudget.Orchestrator.API.Controllers.Monitoring;

/// <summary>
/// Endpoints do Painel Workflow. Todo KPI, grafico e lista do Painel fala do PROJETO ATIVO da
/// sessao, para qualquer perfil (admin ou nao): sem corte por squad e sem corte pelo dono da
/// execucao. A unica excecao e o card "Concluidas · voce" (<c>/team</c>), que segue do usuario
/// logado. As telas de Execucoes, Atividades e Handoffs mantem as proprias regras de escopo.
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
  private readonly IMediator _mediator;

  public DashboardController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// GET /api/dashboard/metrics
  /// Agregacoes operacionais e executivas para a tela de Dashboard, do projeto ativo.
  /// Janela default: mes corrente (UTC).
  /// </summary>
  [HttpGet("metrics")]
  public async Task<ActionResult<DashboardMetricsDto>> Metrics(
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    CancellationToken ct = default)
  {
    var result = await _mediator.Send(new GetDashboardMetricsQuery(from, to, ActiveProjectId()), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/weekly-activity
  /// Atividades da semana corrente (seg-dom) dia a dia, com a semana anterior
  /// alinhada para comparativo sobreposto.
  /// </summary>
  [HttpGet("weekly-activity")]
  public async Task<ActionResult<WeeklyActivityDto>> WeeklyActivity(CancellationToken ct = default)
  {
    var result = await _mediator.Send(new GetWeeklyActivityQuery(User.ScopeUserId()), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/activities
  /// Atividades concluidas por usuario (mes anterior x corrente) e as ultimas
  /// atividades cadastradas com o status atual, do projeto ativo.
  /// </summary>
  [HttpGet("activities")]
  public async Task<ActionResult<ActivityDashboardDto>> Activities(CancellationToken ct = default)
  {
    var result = await _mediator.Send(new GetActivityDashboardQuery(ActiveProjectId()), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/team
  /// Painel operacional do PROJETO ATIVO: atividades em andamento / em testes /
  /// concluidas do projeto, distribuicao por workflow, concluidas por usuario e a serie
  /// semanal por usuario. "Concluidas · voce" continua so do usuario logado.
  /// </summary>
  [HttpGet("team")]
  public async Task<ActionResult<TeamDashboardDto>> Team(
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    CancellationToken ct = default)
  {
    var userId = Guid.TryParse(User.GetUserId(), out var uid) ? uid : (Guid?)null;
    var result = await _mediator.Send(new GetTeamDashboardQuery(userId, ActiveProjectId(), from, to), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/executions
  /// Grade "Atividades do periodo" do Painel: ultima execucao de cada atividade no periodo, em
  /// qualquer status, agrupada antes da paginacao. Diferente de <c>GET /api/executions</c> (tela de Execucoes),
  /// nao recorta pelo dono da execucao: o nao-admin ve as execucoes de todos do projeto.
  /// </summary>
  [HttpGet("executions")]
  public async Task<ActionResult<PagedResult<ExecutionSummaryDto>>> Executions(
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 10,
    CancellationToken ct = default)
  {
    var result = await _mediator.Send(
      new ListExecutionsQuery(From: from, To: to, Page: page, PageSize: pageSize,
        OwnerUserId: null, ProjectId: ActiveProjectId(), LatestPerActivity: true), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/development-time
  /// Grafico "Tempo de desenvolvimento": as 10 execucoes mais recentes do projeto ativo
  /// (com o recorte de equipe e, para nao-admin, do proprio usuario), independente do
  /// status, com o tempo dos agentes e o tempo dos hooks de cada uma.
  /// </summary>
  [HttpGet("development-time")]
  public async Task<ActionResult<DevelopmentTimeDto>> DevelopmentTime(CancellationToken ct = default)
  {
    var projectId = Guid.TryParse(User.GetProjectId(), out var pid) ? pid : (Guid?)null;
    var result = await _mediator.Send(new GetDevelopmentTimeQuery(projectId, User.ScopeUserId()), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/dashboard/executions/{id}
  /// Detalhe do drawer "Visualizar" da tabela "Atividades em andamento": ISSUE, workflow,
  /// inicio/fim, hooks disparados (vezes e tempo) e quem executou, com a squad.
  /// O escopo e o da propria grade (<c>GET /api/dashboard/executions</c>): o projeto ativo da
  /// sessao, para qualquer perfil, sem corte pelo dono. Fora do projeto responde 404, igual a
  /// execucao inexistente.
  /// </summary>
  [HttpGet("executions/{id}")]
  public async Task<ActionResult<DashboardExecutionDetailDto>> ExecutionDetail(string id, CancellationToken ct = default)
  {
    if (!Guid.TryParse(id, out var executionId))
      return BadRequest(new { message = "Invalid execution id." });

    var result = await _mediator.Send(
      new GetDashboardExecutionDetailQuery(executionId, ActiveProjectId()), ct);
    return result is null
      ? NotFound(new { message = $"Execution '{id}' not found." })
      : Ok(result);
  }

  /// <summary>Projeto ativo da sessao (claim <c>projectId</c>), recorte de todo o Painel.</summary>
  private Guid? ActiveProjectId()
    => Guid.TryParse(User.GetProjectId(), out var pid) ? pid : null;
}
