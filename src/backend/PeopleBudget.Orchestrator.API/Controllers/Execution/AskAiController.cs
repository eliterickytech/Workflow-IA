using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Application.Commands.AskAi;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Queries.AskAi;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>
/// "Pergunte para IA" (RIC-20): perguntas do usuario sobre a base de conhecimento.
///
/// <para>Vive na API do ORQUESTRADOR, nao na do RAG, porque e produto: guarda historico por
/// usuario, tem modo de resposta e regra de visibilidade. O RAG e o motor que ela consome —
/// misturar os dois faria a API do motor carregar conversa de usuario.</para>
/// </summary>
[Authorize]
[ApiController]
[Route("api/ask-ai")]
public class AskAiController : ControllerBase
{
  private readonly IMediator _mediator;

  public AskAiController(IMediator mediator) => _mediator = mediator;

  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpPost("ask")]
  public async Task<ActionResult<AskKnowledgeResponse>> Ask(
    [FromBody] AskKnowledgeRequest request, CancellationToken ct)
  {
    var result = await _mediator.Send(new AskKnowledgeCommand(request), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/knowledge/history — trocas anteriores do usuario AUTENTICADO (RIC-229).
  /// O filtro e sempre pelo usuario do token: a conversa costuma conter recorte de
  /// dado do produto e nao e compartilhada.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpGet("history")]
  public async Task<ActionResult<IReadOnlyList<KnowledgeQaMessageDto>>> History(
    [FromQuery] int limit = 50, CancellationToken ct = default)
  {
    var result = await _mediator.Send(new GetMyKnowledgeQaHistoryQuery(limit), ct);
    return Ok(result);
  }

  /// <summary>
  /// DELETE /api/knowledge/history/{id} — apaga a pergunta e, com ela, a resposta.
  /// Sao um documento so. Devolve 404 tanto para inexistente quanto para "nao e seu",
  /// para nao revelar a existencia de um id alheio.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpDelete("history/{id:guid}")]
  public async Task<IActionResult> DeleteHistory(Guid id, CancellationToken ct)
  {
    var deleted = await _mediator.Send(new DeleteKnowledgeQaMessageCommand(id), ct);
    return deleted ? NoContent() : NotFound();
  }

  /// <summary>
  /// POST /api/ask-ai/compare/{messageId}/vote — "Qual respondeu melhor?" de um comparativo
  /// Vetorial x BM25. Um voto por troca, do proprio autor; votar de novo sobrescreve.
  /// 400 para vencedor fora de <c>vector|bm25|tie|none</c>; 404 para troca inexistente,
  /// alheia ou que nao e comparativo (sem distinguir, como no apagar).
  /// </summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpPost("compare/{messageId:guid}/vote")]
  public async Task<IActionResult> VoteComparison(
    Guid messageId, [FromBody] KnowledgeComparisonVoteRequest request, CancellationToken ct)
  {
    var outcome = await _mediator.Send(new VoteKnowledgeComparisonCommand(messageId, request?.Winner), ct);
    return outcome switch
    {
      KnowledgeComparisonVoteOutcome.Saved => NoContent(),
      KnowledgeComparisonVoteOutcome.InvalidWinner => BadRequest(new { message = "Voto invalido. Use vector, bm25, tie ou none." }),
      _ => NotFound(),
    };
  }

  /// <summary>
  /// GET /api/ask-ai/compare/summary — placar do comparativo no projeto ativo: o do usuario
  /// e o geral (% de vitorias de cada metodo, empates, nenhum e tempo medio de cada lado).
  /// </summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpGet("compare/summary")]
  public async Task<ActionResult<KnowledgeComparisonSummaryDto>> ComparisonSummary(CancellationToken ct)
    => Ok(await _mediator.Send(new GetKnowledgeComparisonSummaryQuery(), ct));

  /// <summary>
  /// POST /api/ask-ai/compare/golden-set — roda o comparativo OBJETIVO Vetorial x BM25 no
  /// conjunto de referencia (<c>rag_eval_questions</c>) e devolve a rodada gravada. Sincrono:
  /// cada pergunta e um embedding e duas consultas de indice, sem LLM.
  /// </summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpPost("compare/golden-set")]
  public async Task<ActionResult<RetrievalEvalComparison>> RunGoldenSet(CancellationToken ct)
  {
    try
    {
      return Ok(await _mediator.Send(new RunGoldenSetComparisonCommand(), ct));
    }
    catch (InvalidOperationException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  /// <summary>GET /api/ask-ai/compare/golden-set/latest — ultima rodada; 204 quando nunca rodou.</summary>
  [RbacArea(RbacMatrix.Areas.KnowledgeQa)]
  [HttpGet("compare/golden-set/latest")]
  public async Task<ActionResult<RetrievalEvalComparison>> LatestGoldenSet(CancellationToken ct)
    => await _mediator.Send(new GetLatestGoldenSetComparisonQuery(), ct) is { } run ? Ok(run) : NoContent();
}
