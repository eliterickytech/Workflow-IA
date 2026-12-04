using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Preflight;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <summary>
/// Preflight do desktop (RIC-139). Fase 0 (base runtime) e Fase 1 (providers do
/// usuario) sao consultas; a instalacao (com streaming de passos) vive no
/// <c>PreflightHub</c>. A Fase 1 sempre exige autenticacao. A Fase 0 roda ANTES do
/// login no desktop empacotado (verificar .NET SDK/Node antes de logar), entao a
/// consulta base e liberada sem auth SOMENTE quando <c>PEOPLEBUDGET_BUNDLED=true</c>;
/// fora do bundle (dev/servidor) ela segue exigindo autenticacao — sem superficie
/// anonima de execucao de shell.
/// </summary>
[Authorize]
[ApiController]
[Route("api/preflight")]
public class PreflightController : ControllerBase
{
  private readonly IMediator _mediator;

  public PreflightController(IMediator mediator)
  {
    _mediator = mediator;
  }

  /// <summary>No desktop empacotado a Fase 0 precede o login; fora dele a base
  /// continua atras de autenticacao.</summary>
  private static bool IsBundledDesktop =>
    Environment.GetEnvironmentVariable("PEOPLEBUDGET_BUNDLED") == "true";

  /// <summary>GET /api/preflight — Fase 0: base runtime (.NET SDK, Node, WebView2).
  /// Anonima apenas no desktop empacotado (pre-login); caso contrario exige auth.</summary>
  [HttpGet]
  [AllowAnonymous]
  public async Task<ActionResult<BasePreflightDto>> GetBase(CancellationToken ct)
  {
    if (!IsBundledDesktop && User.Identity?.IsAuthenticated != true)
      return Unauthorized();

    return Ok(await _mediator.Send(new GetBasePreflightQuery(), ct));
  }

  /// <summary>GET /api/preflight/user — Fase 1: providers do usuario logado com
  /// veredito funcional e o gate `>= 1 funcional`.</summary>
  [HttpGet("user")]
  public async Task<ActionResult<UserPreflightDto>> GetUser(
    [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new GetUserPreflightQuery(projectGuid), ct));
  }

  /// <summary>POST /api/preflight/tool-paths — descobre nesta maquina e PERSISTE os
  /// caminhos das ferramentas de CLI/runtime no usuario autenticado. Chamado pelo gate de
  /// configuracao pos-login (RIC-156).</summary>
  [HttpPost("tool-paths")]
  public async Task<ActionResult<ToolPathsResultDto>> DiscoverToolPaths(CancellationToken ct)
    => Ok(await _mediator.Send(new DiscoverAndPersistToolPathsCommand(), ct));

  /// <summary>GET /api/preflight/tool-paths — le os caminhos JA persistidos do usuario
  /// autenticado, sem rodar descoberta. O gate usa isso para decidir se abre o modal.</summary>
  [HttpGet("tool-paths")]
  public async Task<ActionResult<ToolPathsResultDto>> GetToolPaths(CancellationToken ct)
    => Ok(await _mediator.Send(new GetToolPathsQuery(), ct));

  /// <summary>PUT /api/preflight/tool-paths — salva os caminhos das ferramentas informados
  /// MANUALMENTE pelo usuario (RIC-169). Body: um objeto <c>{ ferramenta: caminho }</c>;
  /// valor vazio limpa o cadastro daquela ferramenta.</summary>
  [HttpPut("tool-paths")]
  public async Task<ActionResult<ToolPathsResultDto>> SetToolPaths(
    [FromBody] Dictionary<string, string?> paths, CancellationToken ct)
    => Ok(await _mediator.Send(new SetUserToolPathsCommand(paths), ct));

  /// <summary>GET /api/preflight/gate — veredito consolidado do gate pos-login (RIC-157):
  /// se falta descoberta de caminhos e se os menus devem ser travados por falta de LLM
  /// funcional (admin/global-admin isentos).</summary>
  [HttpGet("gate")]
  public async Task<ActionResult<PreflightGateDto>> GetGate(
    [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new GetPreflightGateQuery(projectGuid), ct));
  }

  /// <summary>POST /api/preflight/verify — verificacao pos-login: re-sonda a LLM padrao
  /// (smoke) e grava no snapshot (fonte unica do header/IA &amp; Integracoes), e concilia as
  /// notificacoes de pre-requisito (runtime base e LLM padrao) no sino. Retorna o estado
  /// da LLM padrao para o semaforo do header.</summary>
  [HttpPost("verify")]
  public async Task<ActionResult<VerifyReadinessResult>> Verify(CancellationToken ct)
    => Ok(await _mediator.Send(new VerifyUserReadinessCommand(), ct));
}
