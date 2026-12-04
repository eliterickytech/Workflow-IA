using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Application.Models.Integrations;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Commands.SpecAssistant;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.SpecAssistant;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

/// <param name="Artifact">
/// SDD corrente. Vai UMA vez, como estado — antes o artefato so chegava ao modelo quando
/// vazava dentro do historico, e era reenviado a cada turno (RIC-121).
/// </param>
/// <summary>
/// Turno da entrevista. <c>CliSessionId</c>/<c>CliTool</c> vem do turno anterior: estando
/// preenchidos (e com a ferramenta ainda correspondendo ao provider default), so a fala nova
/// da PO e enviada ao modelo em vez da conversa inteira (RIC-173). <c>CliArtifactHash</c>
/// diz qual artefato aquela sessao ja conhece.
/// </summary>
public sealed record SpecTurnRequest(
  string Mode, List<SpecTurnMessage> Conversation, string? Artifact = null,
  Guid? CliSessionId = null, string? CliTool = null, string? CliArtifactHash = null);

public sealed record SpecTurnResponse(
  string Message, string Artifact, int Certainty, bool Ready,
  IReadOnlyList<SpecSourceDto> Sources,
  SpecIssueRef? IssueLoaded, string? IssueError,
  Guid? CliSessionId = null, string? CliTool = null, string? CliArtifactHash = null);

public sealed record SpecSourceDto(string Title, string Source, string Lane);

public sealed record SaveSpecRefinementRequest(
  Guid? Id, string? IssueKey, int Mode,
  List<SpecMessageDto> Conversation, string Artifact,
  int Certainty, bool Ready, string? TrackerDescriptionHash,
  Guid? CliSessionId = null, string? CliTool = null, string? CliArtifactHash = null);

public sealed record PublishSpecRequest(bool AcceptPartial);

public sealed record JiraIssueStateDto(
  bool Found, string? Summary, string? Status, int CommentCount, string? DescriptionHash);

/// <summary>
/// Refinamento de ISSUE (Spec Assistant): entrevista iterativa com a PO
/// (modo "negocio") ou com o time (modo "tecnico"). Cada turno reprocessa a
/// conversa inteira + contexto RAG e devolve mensagem, artefato atualizado,
/// certeza (0-100) e o flag de pronto. Templates editaveis em
/// .ai/_shared/templates/spec-assistant/. Toda leitura/escrita de refinamento
/// passa pela Application (MediatR); o controller nao acessa repositorios.
/// </summary>
[Authorize]
[ApiController]
[Route("api/spec-assistant")]
public class SpecAssistantController : ControllerBase
{
  private readonly ISpecRefiner _refiner;
  private readonly ISpecPublisher _publisher;
  private readonly IJiraIssueReader _jira;
  private readonly IMediator _mediator;

  public SpecAssistantController(
    ISpecRefiner refiner,
    ISpecPublisher publisher,
    IJiraIssueReader jira,
    IMediator mediator)
  {
    _refiner = refiner;
    _publisher = publisher;
    _jira = jira;
    _mediator = mediator;
  }

  private string CurrentUserId()
    => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;

  /// <summary>POST /api/spec-assistant/turn — proximo turno da entrevista.
  /// Gatilho "/ISSUE CHAVE-123" numa mensagem importa a issue do Jira do usuario.</summary>
  [HttpPost("turn")]
  public async Task<ActionResult<SpecTurnResponse>> Turn([FromBody] SpecTurnRequest request, CancellationToken ct)
  {
    if (request.Conversation is not { Count: > 0 })
      return BadRequest(new { message = "Conversation nao pode ser vazia." });

    var userId = CurrentUserId();

    var cliSession = request.CliSessionId is { } sessionId && !string.IsNullOrWhiteSpace(request.CliTool)
      ? new SpecCliSession(sessionId, request.CliTool, request.CliArtifactHash)
      : null;

    var result = await _refiner.NextTurnAsync(
      request.Mode?.ToLowerInvariant() == "tecnico" ? "tecnico" : "negocio",
      request.Conversation, userId, request.Artifact, cliSession, ct);

    return Ok(new SpecTurnResponse(
      result.Message,
      result.Artifact,
      result.Certainty,
      result.Ready,
      result.Sources.Select(s => new SpecSourceDto(s.Title, s.Source, s.Lane)).ToList(),
      result.IssueLoaded,
      result.IssueError,
      result.CliSession?.Id,
      result.CliSession?.Tool,
      result.CliSession?.ArtifactHash));
  }

  /// <summary>GET refinements/draft?issueKey=&amp;mode= — retoma rascunho da base.</summary>
  [HttpGet("refinements/draft")]
  public async Task<ActionResult<SpecRefinementDto>> Draft(
    [FromQuery] string issueKey, [FromQuery] int mode, CancellationToken ct)
  {
    var spec = await _mediator.Send(new GetSpecRefinementDraftQuery(issueKey, (ESpecRefinementMode)mode), ct);
    return spec is null ? NotFound() : Ok(spec);
  }

  /// <summary>GET refinements — historico de sessoes do usuario.</summary>
  [HttpGet("refinements")]
  public async Task<ActionResult<IReadOnlyList<SpecRefinementDto>>> Mine(
    [FromQuery] int limit = 20, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    var userId = Guid.TryParse(CurrentUserId(), out var g) ? g : Guid.Empty;
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var list = await _mediator.Send(new ListSpecRefinementsQuery(userId, limit, projectGuid), ct);
    return Ok(list);
  }

  /// <summary>GET refinements/{id} — abre um refinamento da sidebar.</summary>
  [HttpGet("refinements/{id:guid}")]
  public async Task<ActionResult<SpecRefinementDto>> GetById(Guid id, CancellationToken ct)
  {
    var spec = await _mediator.Send(new GetSpecRefinementByIdQuery(id), ct);
    return spec is null ? NotFound() : Ok(spec);
  }

  /// <summary>GET refinements/sidebar — refinamentos do usuario enriquecidos
  /// com o sprint da issue (uma busca em lote no Jira) para o agrupador
  /// Sprint Atual / Sprint Passada da tela.</summary>
  [HttpGet("refinements/sidebar")]
  public async Task<ActionResult<IReadOnlyList<SpecSidebarItemDto>>> Sidebar(
    [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var list = await _mediator.Send(new GetSpecSidebarQuery(CurrentUserId(), projectGuid), ct);
    return Ok(list);
  }

  /// <summary>POST refinements — salva/upserta o rascunho (Salvar + autosave).</summary>
  [HttpPost("refinements")]
  public async Task<ActionResult<SpecRefinementDto>> Save(
    [FromBody] SaveSpecRefinementRequest request, CancellationToken ct)
  {
    var userId = Guid.TryParse(CurrentUserId(), out var g) ? g : Guid.Empty;
    var dto = await _mediator.Send(new SaveSpecRefinementCommand(
      request.Id, request.IssueKey, (ESpecRefinementMode)request.Mode,
      request.Conversation, request.Artifact ?? string.Empty,
      request.Certainty, request.Ready, request.TrackerDescriptionHash, userId,
      request.CliSessionId, request.CliTool, request.CliArtifactHash), ct);
    return Ok(dto);
  }

  /// <summary>POST refinements/{id}/publish — gate de certeza + Jira wiki markup +
  /// PUT na descricao + versionamento semver.</summary>
  [HttpPost("refinements/{id:guid}/publish")]
  public async Task<ActionResult<SpecPublishOutcome>> Publish(
    Guid id, [FromBody] PublishSpecRequest request, CancellationToken ct)
  {
    var outcome = await _publisher.PublishAsync(id, CurrentUserId(), request.AcceptPartial, ct);
    return outcome.Ok ? Ok(outcome) : BadRequest(outcome);
  }

  /// <summary>GET issue-state?issueKey= — estado da issue no Jira p/ resolucao
  /// rascunho x Jira (hash da descricao detecta edicao externa).</summary>
  [HttpGet("issue-state")]
  public async Task<ActionResult<JiraIssueStateDto>> IssueState(
    [FromQuery] string issueKey, CancellationToken ct)
  {
    var issue = await _jira.GetIssueAsync(CurrentUserId(), issueKey.Trim().ToUpperInvariant(), ct);
    if (issue is null) return Ok(new JiraIssueStateDto(false, null, null, 0, null));

    var hash = string.IsNullOrEmpty(issue.Description)
      ? null
      : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(issue.Description))).ToLowerInvariant();

    return Ok(new JiraIssueStateDto(true, issue.Summary, issue.Status, issue.Comments.Count, hash));
  }
}
