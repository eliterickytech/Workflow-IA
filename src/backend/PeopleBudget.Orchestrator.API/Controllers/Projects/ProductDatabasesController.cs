using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

/// <summary>
/// Bancos do produto por ambiente do PROJETO do usuario (claim <c>projectId</c>), em
/// <c>project_settings.productDatabases</c>. Cada ambiente vira o servidor MCP
/// <c>mongodb-&lt;ambiente&gt;</c>. A connection string so entra (PUT) e nunca sai: a leitura
/// devolve se ela esta cadastrada e o host do cluster.
/// </summary>
[Authorize]
[ApiController]
[Route("api/admin/product-databases")]
public class ProductDatabasesController : ControllerBase
{
  private readonly IMediator _mediator;

  public ProductDatabasesController(IMediator mediator) => _mediator = mediator;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ProductDatabaseEnvironmentDto>>> List(CancellationToken ct)
  {
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    return Ok(await _mediator.Send(new GetProductDatabasesQuery(projectId), ct));
  }

  [HttpPut]
  public async Task<ActionResult<ProductDatabaseEnvironmentDto>> Upsert(
    [FromBody] UpsertProductDatabaseRequest request, CancellationToken ct)
  {
    if (!User.IsAdmin()) return Forbid();
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      return Ok(await _mediator.Send(new UpsertProductDatabaseCommand(request, Actor(), projectId), ct));
    }
    catch (DomainException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpDelete("{environment}")]
  public async Task<IActionResult> Delete(string environment, CancellationToken ct)
  {
    if (!User.IsAdmin()) return Forbid();
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      await _mediator.Send(new DeleteProductDatabaseCommand(environment, Actor(), projectId), ct);
      return NoContent();
    }
    catch (DomainException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPost("{environment}/test")]
  public async Task<ActionResult<ProductDatabaseTestDto>> Test(string environment, CancellationToken ct)
  {
    if (!User.IsAdmin()) return Forbid();
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      return Ok(await _mediator.Send(new TestProductDatabaseCommand(environment, projectId), ct));
    }
    catch (DomainException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpGet("{environment}/tenants")]
  public async Task<ActionResult<IReadOnlyList<ProductDatabaseTenantDto>>> Tenants(
    string environment, [FromQuery] bool refresh, CancellationToken ct)
  {
    if (!TryGetProjectId(out var projectId))
      return BadRequest(new { message = "Projeto nao identificado no token." });
    try
    {
      return Ok(await _mediator.Send(new GetProductDatabaseTenantsQuery(environment, projectId, refresh), ct));
    }
    catch (DomainException ex) { return BadRequest(new { message = ex.Message }); }
  }

  private Guid Actor()
    => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) ? id : Guid.Empty;

  private bool TryGetProjectId(out Guid projectId)
    => Guid.TryParse(User.GetProjectId(), out projectId);
}
