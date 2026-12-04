using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Authorization;
using PeopleBudget.Orchestrator.Application.Commands.LlmProviders;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.LlmProviders;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

/// <summary>GET /api/llm-providers — catalogo de provedores LLM ativos para a UI
/// montar os tiles (id, nome, displayName, icone, cor). Sem segredo: a chave e
/// cadastrada por usuario (cifrada) via /api/users/me/settings.</summary>
[Authorize]
[ApiController]
[Route("api/llm-providers")]
public class LlmProvidersController : ControllerBase
{
  private readonly IMediator _mediator;

  public LlmProvidersController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<LlmProviderDto>>> List([FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new ListLlmProvidersQuery(projectGuid), ct));
  }

  /// <summary>
  /// PUT /api/llm-providers/{id}/models — define o catalogo de modelos do provider
  /// (RIC-215). Recebe a LISTA INTEIRA porque a regra "exatamente um padrao" so pode
  /// ser avaliada com o conjunto: habilitar/desabilitar um por vez passaria por
  /// estados invalidos. Modelo ausente da lista e removido.
  ///
  /// Escrita em area administrativa: o gate central exige admin (RIC-185).
  /// </summary>
  [HttpPut("{id}/models")]
  public async Task<ActionResult<LlmProviderDto>> SetModels(
    string id,
    [FromBody] IReadOnlyList<LlmModelInput> models,
    CancellationToken ct = default)
    => Ok(await _mediator.Send(new SetLlmProviderModelsCommand(id, models), ct));

  /// <summary>GET /api/llm-providers/readiness — prontidao por provider para o
  /// usuario atual: token de API cadastrado e/ou sessao CLI (instalada +
  /// autenticada) no host. A UI usa para habilitar so o que da pra executar; o
  /// disparo usa como barreira de preflight.</summary>
  [HttpGet("readiness")]
  public async Task<ActionResult<IReadOnlyList<LlmProviderReadinessDto>>> Readiness(
    [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new GetLlmProviderReadinessQuery(projectGuid), ct));
  }

  /// <summary>GET /api/llm-providers/default-channel — canal de execucao da LLM DEFAULT do
  /// usuario atual ("None" | "ApiKey" | "Cli"), do snapshot (sem probe). A UI usa para
  /// habilitar/desabilitar os fluxos que dependem da LLM (Pergunte para a IA, Refinamento).</summary>
  [HttpGet("default-channel")]
  public async Task<ActionResult<object>> DefaultChannel(CancellationToken ct = default)
    => Ok(new { channel = await _mediator.Send(new GetDefaultLlmChannelQuery(), ct) });

  /// <summary>GET /api/llm-providers/cli-status — status das CLIs para a tela
  /// "Provedores LLM": CARREGA do banco (snapshot em users.projects[].llmProviders[])
  /// e sonda a CLI SO na 1a vez (snapshot vazio). Nao re-sonda a cada abertura.</summary>
  [HttpGet("cli-status")]
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  public async Task<ActionResult<IReadOnlyList<LlmProviderCliStatusDto>>> CliStatus(
    [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new GetLlmProviderCliStatusQuery(projectGuid), ct));
  }

  /// <summary>POST /api/llm-providers/{providerId}/cli-status/reprobe — re-sonda a
  /// CLI de um provider e regrava o snapshot (acao do slider apos instalar/
  /// autenticar/testar). 404 se o provider nao existe no catalogo.</summary>
  [HttpPost("{providerId}/cli-status/reprobe")]
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  public async Task<ActionResult<LlmProviderCliStatusDto>> ReprobeCliStatus(
    string providerId, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    if (!Guid.TryParse(providerId, out var pid))
      return BadRequest("providerId invalido.");

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ReprobeLlmProviderCliCommand(pid, projectGuid), ct);
    return result is null ? NotFound() : Ok(result);
  }
}
