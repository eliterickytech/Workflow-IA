using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Queries.Dashboard;

namespace PeopleBudget.Orchestrator.API.Controllers.Monitoring;

[Authorize]
[ApiController]
[Route("api/mongo-reviews")]
public sealed class MongoReviewsController(IMediator mediator, IMongoReviewService reviews) : ControllerBase
{
  [HttpGet("dashboard")]
  public Task<MongoEfficiencyDashboard> Dashboard([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    => mediator.Send(new GetMongoEfficiencyQuery(from, to), ct);

  [HttpGet("{id:guid}")]
  public Task<MongoReviewDetail> Detail(Guid id, CancellationToken ct) => reviews.DetailAsync(id, ct);

  /// <summary>Linha de base MongoDB do repositorio na atividade da execucao; consumido pelo gate de
  /// entrega do ma-hooks quando o diff altera acesso ao MongoDB.</summary>
  [HttpGet("baseline")]
  public Task<MongoBaselineStatus> Baseline([FromQuery] Guid executionId, [FromQuery] string repository, CancellationToken ct)
    => reviews.BaselineAsync(executionId, repository, ct);

  public sealed record CommitCheck(Guid ExecutionId, string Repository, string Revision);
  [HttpPost("check")]
  public Task<MongoReviewGate> Check([FromBody] CommitCheck input, CancellationToken ct)
    => reviews.CheckAsync(input.ExecutionId, input.Repository, input.Revision, ct);
}
