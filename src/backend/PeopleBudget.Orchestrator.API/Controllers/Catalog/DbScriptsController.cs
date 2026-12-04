using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

/// <summary>
/// Scripts de banco do projeto ativo: cadastro com historico de versoes e execucao em background
/// (extracao CSV, dry-run e apply) contra <c>mongodb-dev</c> ou <c>mongodb-prod</c>. O acesso
/// (Desenvolvedor e Administrador) e cobrado no servico, igual para a tela e para as tools.
/// </summary>
[Authorize]
[ApiController]
[Route("api/db-scripts")]
public class DbScriptsController(
  IDbScriptService scripts,
  IProductDatabaseEnvironments environments,
  ICurrentUserService currentUser) : ControllerBase
{
  /// <summary>Corpo do pedido de execucao.</summary>
  public sealed record RunBody(
    string Script,
    string Environment,
    string Tenant,
    Dictionary<string, JsonElement>? Parameters,
    string? Mode,
    Guid? DryRunId,
    string? Issue,
    string? OutputPath);

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<DbScript>>> List([FromQuery] bool includeInactive = true, CancellationToken ct = default)
    => Ok(await scripts.ListAsync(Project(), includeInactive, ct));

  [HttpGet("{idOrKey}")]
  public async Task<ActionResult<DbScript>> Get(string idOrKey, CancellationToken ct)
    => Ok(await scripts.GetAsync(Project(), idOrKey, ct));

  [HttpPost]
  public async Task<ActionResult<DbScript>> Create([FromBody] DbScriptInput input, CancellationToken ct)
    => Ok(await scripts.CreateAsync(Project(), input, DbScriptAccessPolicy.ActorOf(currentUser), ct));

  [HttpPut("{id:guid}")]
  public async Task<ActionResult<DbScript>> Update(Guid id, [FromBody] DbScriptInput input, CancellationToken ct)
    => Ok(await scripts.UpdateAsync(Project(), id, input, DbScriptAccessPolicy.ActorOf(currentUser), ct));

  [HttpDelete("{id:guid}")]
  public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
  {
    await scripts.DeactivateAsync(Project(), id, DbScriptAccessPolicy.ActorOf(currentUser), ct);
    return NoContent();
  }

  [HttpGet("{id:guid}/versions")]
  public async Task<ActionResult<IReadOnlyList<DbScriptVersion>>> Versions(Guid id, CancellationToken ct)
    => Ok(await scripts.ListVersionsAsync(Project(), id, ct));

  /// <summary>Tenants do ambiente, para o formulario de execucao.</summary>
  [HttpGet("tenants")]
  public async Task<IActionResult> Tenants([FromQuery] string environment, CancellationToken ct)
  {
    Require();
    var tenants = await environments.ListTenantsAsync(Project(), environment, refresh: false, ct);
    return Ok(tenants.Where(t => t.IsActive).Select(t => new { client = t.ClientName, smallName = t.SmallName, database = t.Database }));
  }

  [HttpPost("runs")]
  public async Task<ActionResult<DbScriptRun>> Run([FromBody] RunBody body, CancellationToken ct)
  {
    var script = await scripts.GetAsync(Project(), body.Script, ct);
    var mode = string.IsNullOrWhiteSpace(body.Mode)
      ? (script.Writes ? DbScriptRunModes.DryRun : DbScriptRunModes.Extract)
      : body.Mode;
    var run = await scripts.StartRunAsync(new DbScriptRunRequest(
      Project(), script.Key, body.Environment, body.Tenant, body.Parameters ?? new Dictionary<string, JsonElement>(), mode,
      body.DryRunId, body.Issue, body.OutputPath, "portal"), DbScriptAccessPolicy.ActorOf(currentUser), ct);
    return Ok(run);
  }

  [HttpGet("runs")]
  public async Task<ActionResult<IReadOnlyList<DbScriptRun>>> Runs([FromQuery] Guid? scriptId, [FromQuery] int limit = 30, CancellationToken ct = default)
  {
    Require();
    return Ok(await scripts.ListRunsAsync(Project(), scriptId, limit, ct));
  }

  [HttpGet("runs/{runId:guid}")]
  public async Task<ActionResult<DbScriptRun>> GetRun(Guid runId, CancellationToken ct)
  {
    Require();
    return Ok(await scripts.GetRunAsync(Project(), runId, ct));
  }

  [HttpPost("runs/{runId:guid}/cancel")]
  public async Task<ActionResult<DbScriptRun>> Cancel(Guid runId, CancellationToken ct)
    => Ok(await scripts.CancelRunAsync(Project(), runId, DbScriptAccessPolicy.ActorOf(currentUser), ct));

  /// <summary>Baixa o arquivo gerado (extracao ou backup), pelo indice na lista da execucao.</summary>
  [HttpGet("runs/{runId:guid}/files/{index:int}")]
  public async Task<IActionResult> Download(Guid runId, int index, CancellationToken ct)
  {
    Require();
    var run = await scripts.GetRunAsync(Project(), runId, ct);
    if (index < 0 || index >= run.Files.Count)
      return NotFound();
    var path = run.Files[index].Path;
    if (!System.IO.File.Exists(path))
      throw new DomainException($"O arquivo '{Path.GetFileName(path)}' nao esta mais em '{Path.GetDirectoryName(path)}'.");
    return PhysicalFile(path, "text/csv", Path.GetFileName(path));
  }

  private Guid Project()
  {
    Require();
    return currentUser.ActiveProjectId
      ?? throw new DomainException("Sem projeto ativo na sessao: selecione o projeto antes de usar os scripts de banco.");
  }

  private void Require()
  {
    if (!DbScriptAccessPolicy.ActorOf(currentUser).CanUseScripts)
      throw new DbScriptForbiddenException("Scripts de banco: acesso so para Desenvolvedor e Administrador.");
  }
}
