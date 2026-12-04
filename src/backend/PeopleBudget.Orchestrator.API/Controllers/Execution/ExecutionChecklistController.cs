using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>
/// Checklist obrigatorio da execucao (linha do tempo da atividade). A tela so le; o agente marca pelas
/// tools <c>checklist_*</c> do MCP nativo e o gate de entrega do <c>ma-hooks</c> registra aqui a
/// evidencia que verificou dos itens fixos.
/// </summary>
[Authorize]
[ApiController]
[Route("api/executions/{id:guid}/checklist")]
public sealed class ExecutionChecklistController(IExecutionChecklistService checklist) : ControllerBase
{
  /// <summary>GET /api/executions/{id}/checklist — monta quando falta (execucao em andamento com ISSUE).
  /// 204 quando a execucao nao tem checklist (sem ISSUE ou encerrada antes da regra).</summary>
  [HttpGet]
  public async Task<ActionResult<ExecutionChecklistDto>> Get(Guid id, CancellationToken ct)
    => await checklist.EnsureAsync(id, ct) is { } dto ? Ok(dto) : NoContent();

  /// <summary>POST /api/executions/{id}/checklist/system — marcacao de item fixo com a evidencia que o
  /// gate de entrega verificou (branch, PR, comentario na ISSUE).</summary>
  [HttpPost("system")]
  public async Task<ActionResult<ExecutionChecklistDto>> MarkSystem(
    Guid id, [FromBody] ExecutionChecklistSystemMarkRequest request, CancellationToken ct)
  {
    if (ParseKind(request.Kind) is not { } kind)
      return BadRequest(new { message = "kind deve ser branch, pull-request ou tracker-comment." });
    if (string.IsNullOrWhiteSpace(request.Evidence))
      return BadRequest(new { message = "evidence obrigatoria." });
    return await checklist.MarkSystemAsync(id, kind, request.Evidence, ct) is { } dto ? Ok(dto) : NoContent();
  }

  private static EChecklistItemKind? ParseKind(string? kind) => (kind ?? string.Empty).Trim().ToLowerInvariant() switch
  {
    "branch" => EChecklistItemKind.Branch,
    "pull-request" or "pullrequest" => EChecklistItemKind.PullRequest,
    "tracker-comment" or "trackercomment" => EChecklistItemKind.TrackerComment,
    _ => null,
  };
}
