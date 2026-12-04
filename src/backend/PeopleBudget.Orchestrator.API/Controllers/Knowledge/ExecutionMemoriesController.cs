using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.ExecutionMemories;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.ExecutionMemories;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Knowledge;

/// <summary>
/// Memorias de execucao (Memoria &gt; Memorias de Execucao). Somente leitura e curadoria: quem
/// escreve a memoria e o MAF, ao fim de cada execucao. O escopo padrao e o projeto ativo da
/// sessao; <c>projectId</c> na query restringe, nunca amplia.
/// </summary>
[Authorize]
[ApiController]
[Route("api/execution-memories")]
public class ExecutionMemoriesController : ControllerBase
{
  private const string NotFoundMessage = "Memoria de execucao nao encontrada.";

  private readonly IMediator _mediator;

  public ExecutionMemoriesController(IMediator mediator) => _mediator = mediator;

  /// <summary>GET /api/execution-memories — memorias do projeto, inclusive descartadas.</summary>
  /// <param name="projectId">Projeto pedido; vazio = projeto ativo da sessao.</param>
  /// <param name="limit">Quantidade maxima (1 a 2000).</param>
  /// <param name="ct">Token de cancelamento.</param>
  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ExecutionMemoryDto>>> List(
    [FromQuery] string? projectId = null, [FromQuery] int limit = 500, CancellationToken ct = default)
    => Ok(await _mediator.Send(
      new ListExecutionMemoriesQuery(ResolveProjectId(projectId), Math.Clamp(limit, 1, 2000)), ct));

  /// <summary>GET /api/execution-memories/{id} — detalhe com o conteudo destilado.</summary>
  [HttpGet("{id:guid}")]
  public async Task<ActionResult<ExecutionMemoryDetailDto>> GetById(
    Guid id, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    var dto = await _mediator.Send(new GetExecutionMemoryByIdQuery(id, ResolveProjectId(projectId)), ct);
    return dto is null ? NotFound(new { message = NotFoundMessage }) : Ok(dto);
  }

  /// <summary>POST /api/execution-memories/{id}/approve — marca como validada por pessoa.</summary>
  [HttpPost("{id:guid}/approve")]
  public Task<ActionResult<ExecutionMemoryDetailDto>> Approve(Guid id, CancellationToken ct)
    => CurateAsync(id, ExecutionMemoryCuration.Approve, ct);

  /// <summary>POST /api/execution-memories/{id}/discard — descarta (o RAG passa a ignorar).</summary>
  [HttpPost("{id:guid}/discard")]
  public Task<ActionResult<ExecutionMemoryDetailDto>> Discard(Guid id, CancellationToken ct)
    => CurateAsync(id, ExecutionMemoryCuration.Discard, ct);

  /// <summary>POST /api/execution-memories/{id}/restore — desfaz o descarte.</summary>
  [HttpPost("{id:guid}/restore")]
  public Task<ActionResult<ExecutionMemoryDetailDto>> Restore(Guid id, CancellationToken ct)
    => CurateAsync(id, ExecutionMemoryCuration.Restore, ct);

  private async Task<ActionResult<ExecutionMemoryDetailDto>> CurateAsync(
    Guid id, ExecutionMemoryCuration action, CancellationToken ct)
  {
    if (!CanCurate()) return Forbid();
    var dto = await _mediator.Send(new CurateExecutionMemoryCommand(id, ResolveProjectId(null), action), ct);
    return dto is null ? NotFound(new { message = NotFoundMessage }) : Ok(dto);
  }

  private bool CanCurate() => User.IsAdmin() || User.IsGlobalAdmin();

  private Guid? ResolveProjectId(string? requested)
    => Guid.TryParse(requested, out var asked) ? asked
      : Guid.TryParse(User.GetProjectId(), out var active) ? active : null;
}
