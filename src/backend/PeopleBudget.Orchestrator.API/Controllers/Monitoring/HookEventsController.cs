using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Hooks;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Hooks;
using PeopleBudget.Orchestrator.Shared.Hooks;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Monitoring;

/// <summary>
/// Telemetria de hooks (RIC-51 / HOOKS-2). Endpoint global (sessoes livres, sem
/// execucao) + painel agregado de efetividade. Hooks dentro de workflow usam
/// POST /api/executions/{id}/hook-events (ExecutionsController), que tambem grava
/// nesta colecao.
/// </summary>
[Authorize]
[ApiController]
[Route("api/hook-events")]
public class HookEventsController : ControllerBase
{
  private readonly IMediator _mediator;

  public HookEventsController(IMediator mediator) => _mediator = mediator;

  private string? CurrentActorId()
    => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");

  /// <summary>Projeto ativo do token da sessao: o do Portal ou o do harness que disparou o hook.</summary>
  private Guid? CurrentProjectId()
    => Guid.TryParse(User.GetProjectId(), out var projectId) ? projectId : null;

  /// <summary>POST /api/hook-events — registra um hook-event fora de execucao.</summary>
  [HttpPost]
  public async Task<IActionResult> Record([FromBody] RecordHookEventGlobalRequest request, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(request.HookName) || string.IsNullOrWhiteSpace(request.Status))
      return BadRequest(new { message = "HookName e Status sao obrigatorios." });

    await _mediator.Send(new RecordGlobalHookEventCommand(
      request.HookName, request.Status, request.Output, request.Error,
      request.StartedAt, request.CompletedAt, request.SessionId, request.ExecutionId,
      CurrentActorId(), CurrentProjectId()), ct);
    return Accepted();
  }

  /// <summary>GET /api/hook-events/stats?days=30 — painel de efetividade do PROJETO ATIVO da sessao:
  /// cada produto tem os proprios guardrails disparando, e o total misturado nao diz nada sobre
  /// nenhum deles.</summary>
  [HttpGet("stats")]
  public async Task<ActionResult<HookStatsResponse>> Stats([FromQuery] int days = 30, CancellationToken ct = default)
    => Ok(await _mediator.Send(new GetHookStatsQuery(days, CurrentProjectId()), ct));
}
