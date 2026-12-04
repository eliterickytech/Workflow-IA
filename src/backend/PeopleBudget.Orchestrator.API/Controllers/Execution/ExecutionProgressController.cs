using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

[Authorize]
[ApiController]
[Route("api/executions/{id:guid}/progress")]
public sealed class ExecutionProgressController(IExecutionProgressStore progress) : ControllerBase
{
  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ExecutionProgressSnapshot>>> Get(Guid id, CancellationToken ct)
  {
    return Ok(await progress.GetAsync(id, ct));
  }
}
