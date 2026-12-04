using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>
/// GET /api/handoffs — tela "Handoff e Tokens": a passagem de bastao entre as etapas das
/// execucoes do PROJETO ATIVO da sessao, com tokens e custo de cada entrega. So leitura.
///
/// <para>Area de Auditoria: e telemetria de conducao, como os hook-events, e fica fora da
/// allow-list dos perfis restritos. Quem nao e admin enxerga so as proprias execucoes.</para>
/// </summary>
[Authorize]
[ApiController]
[Route("api/handoffs")]
[RbacArea(RbacMatrix.Areas.Audit)]
public class HandoffsController : ControllerBase
{
  private readonly IMediator _mediator;

  public HandoffsController(IMediator mediator) => _mediator = mediator;

  /// <summary>Handoffs das execucoes iniciadas nos ultimos <paramref name="days"/> dias.</summary>
  /// <param name="days">Janela em dias (padrao 30, maximo 365).</param>
  /// <param name="limit">Maximo de execucoes consideradas (padrao 50, maximo 200).</param>
  [HttpGet]
  public async Task<ActionResult<HandoffsDto>> List(
    [FromQuery] int days = ListHandoffsQueryHandler.DefaultDays,
    [FromQuery] int limit = ListHandoffsQueryHandler.DefaultLimit,
    CancellationToken ct = default)
  {
    var projectId = Guid.TryParse(User.GetProjectId(), out var pid) ? pid : (Guid?)null;
    var result = await _mediator.Send(
      new ListHandoffsQuery(projectId, User.ScopeUserId(), days, limit), ct);
    return Ok(result);
  }
}
