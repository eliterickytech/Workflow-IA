using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Bootstrap;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Queries.Bootstrap;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Web.Authorization;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

/// <summary>
/// Arquivos de bootstrap por projeto (RIC-280): o <c>AGENTS.md</c> generico da raiz e o
/// <c>.ai/&lt;slug&gt;/PROJECT.md</c> do projeto. Leitura dos documentos renderizados do projeto
/// ativo, leitura e edicao dos modelos (compartilhado ou sobrescrita do projeto) e
/// re-renderizacao sob demanda.
///
/// <para>Nenhum endpoint aqui escreve em disco. Materializar e papel da Sincronizacao do
/// Ambiente (<c>/api/environment-sync</c>), por acao da pessoa.</para>
/// </summary>
[Authorize]
[ApiController]
[Route("api/bootstrap-documents")]
public class BootstrapDocumentsController : ControllerBase
{
  private readonly IMediator _mediator;
  private readonly ICurrentUserService _currentUser;

  public BootstrapDocumentsController(IMediator mediator, ICurrentUserService currentUser)
  {
    _mediator = mediator;
    _currentUser = currentUser;
  }

  /// <summary>GET /api/bootstrap-documents/me — arquivos de bootstrap renderizados do projeto
  /// ativo da sessao (versao, hash e texto de cada um). 404 enquanto nenhum foi renderizado.</summary>
  [RbacArea(RbacMatrix.Areas.SettingsPersonal)]
  [HttpGet("me")]
  public async Task<ActionResult<IReadOnlyList<BootstrapDocumentDto>>> GetMine(CancellationToken ct)
  {
    if (_currentUser.ActiveProjectId is not { } projectId)
      return BadRequest(new { message = "Sessao sem projeto ativo." });

    var result = await _mediator.Send(new GetBootstrapDocumentQuery(projectId), ct);
    return result.Count == 0 ? NotFound() : Ok(result);
  }

  /// <summary>GET /api/bootstrap-documents/template?file=&amp;projectId= — texto de um modelo
  /// (<c>AGENTS.md</c>, o padrao, ou <c>PROJECT.md</c>). Sem projeto, o compartilhado; com
  /// projeto, o efetivo dele (sobrescrita ou compartilhado). Leitura na area de Orquestracao: e
  /// onde a tela Modelos de Prompt o exibe; a escrita fica em Configuracao do sistema. O
  /// compartilhado so e lido pelo Administrador Global, como os demais modelos sem projeto.</summary>
  [RbacArea(RbacMatrix.Areas.Orchestration)]
  [HttpGet("template")]
  public async Task<ActionResult<BootstrapTemplateDto>> GetTemplate(
    [FromQuery] Guid? projectId, [FromQuery] string? file, CancellationToken ct)
  {
    if (projectId is null)
      SharedPromptTemplatePolicy.EnsureCanView(_currentUser, projectId);

    var templateName = string.IsNullOrWhiteSpace(file) ? BootstrapDocument.AgentsFileName : file.Trim();
    var result = await _mediator.Send(new GetBootstrapTemplateQuery(templateName, projectId), ct);
    return result is null
      ? NotFound(new { message = $"Modelo do {templateName} ausente; rode as migrations." })
      : Ok(result);
  }

  /// <summary>PUT /api/bootstrap-documents/template — substitui um modelo e re-renderiza os
  /// projetos afetados. Texto vazio com projeto remove a sobrescrita daquele projeto. Sem
  /// <c>file</c>, o modelo e o do <c>AGENTS.md</c>.</summary>
  [RbacArea(RbacMatrix.Areas.SettingsSystem)]
  [HttpPut("template")]
  public async Task<ActionResult<BootstrapTemplateDto>> UpdateTemplate(
    [FromBody] UpdateBootstrapTemplateRequest request, CancellationToken ct)
  {
    var templateName = string.IsNullOrWhiteSpace(request.File) ? BootstrapDocument.AgentsFileName : request.File.Trim();
    var result = await _mediator.Send(
      new UpdateBootstrapTemplateCommand(templateName, request.ProjectId, request.Template, _currentUser.UserId ?? Guid.Empty), ct);
    return Ok(result);
  }

  /// <summary>POST /api/bootstrap-documents/refresh?projectId= — re-renderiza os arquivos de
  /// bootstrap do projeto (padrao: o ativo). Nao toca o disco.</summary>
  [RbacArea(RbacMatrix.Areas.SettingsSystem)]
  [HttpPost("refresh")]
  public async Task<ActionResult<IReadOnlyList<BootstrapDocumentDto>>> Refresh([FromQuery] Guid? projectId, CancellationToken ct)
  {
    var target = projectId ?? _currentUser.ActiveProjectId;
    if (target is not { } resolved)
      return BadRequest(new { message = "Informe o projeto ou entre com um projeto ativo." });

    var result = await _mediator.Send(new RefreshBootstrapDocumentCommand(resolved, _currentUser.UserId ?? Guid.Empty), ct);
    return result.Count == 0
      ? NotFound(new { message = "Projeto inexistente ou modelos de bootstrap ausentes." })
      : Ok(result);
  }
}

/// <summary>Corpo do PUT do modelo: arquivo (<c>AGENTS.md</c>, o padrao, ou <c>PROJECT.md</c>),
/// projeto opcional (nulo = compartilhado) e o texto.</summary>
public sealed record UpdateBootstrapTemplateRequest(Guid? ProjectId, string? Template, string? File = null);
