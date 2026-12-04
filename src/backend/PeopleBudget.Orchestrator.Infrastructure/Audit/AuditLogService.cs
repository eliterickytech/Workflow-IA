using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Infrastructure.Audit;

/// <summary>
/// Implementacao do servico de audit log.
/// Captura IP + User-Agent automaticamente via IHttpContextAccessor
/// (nullable — em handlers fora de request HTTP, ambos sao null).
///
/// Deriva canal/categoria/resultado e, em requisicoes HTTP, anexa o payload
/// (request/response/erro) capturado pelo middleware via IAuditRequestContext,
/// marcando que houve evento de dominio (para evitar duplicacao com o evento
/// http fallback do middleware). Anexa tambem o contexto HTTP (caminho real, perfil,
/// alvo, origem/ISSUE) que o middleware montou antes do pipeline.
///
/// Falhas ao gravar audit NAO devem quebrar o fluxo principal — sao
/// logadas e ignoradas. Refinamento futuro: outbox + retry.
///
/// <para>A gravacao NAO usa o token de quem chama. Numa requisicao HTTP esse token e o
/// <c>RequestAborted</c>, que dispara quando o cliente fecha a conexao — e o middleware grava
/// o evento http DEPOIS de devolver a resposta. O <c>ma-hooks</c> recebe o 200 e fecha a
/// conexao na hora: o insert era cancelado no meio e o registro se perdia, com um ERR no log
/// a cada evento de hook. A trilha de auditoria nao pode depender de o cliente esperar; o
/// limite e o prazo proprio da gravacao.</para>
/// </summary>
public class AuditLogService : IAuditLogService
{

  private readonly IAuditLogRepository _repository;
  private readonly IHttpContextAccessor? _httpContextAccessor;
  private readonly IAuditRequestContext? _requestContext;
  private readonly ILogger<AuditLogService>? _logger;

  public AuditLogService(
    IAuditLogRepository repository,
    IHttpContextAccessor? httpContextAccessor = null,
    ILogger<AuditLogService>? logger = null,
    IAuditRequestContext? requestContext = null)
  {
    _repository = repository;
    _httpContextAccessor = httpContextAccessor;
    _logger = logger;
    _requestContext = requestContext;
  }

  public async Task RecordAsync(
    string action,
    string actorUserId,
    string actorEmail,
    string? targetUserId = null,
    string? targetEmail = null,
    IReadOnlyDictionary<string, string>? details = null,
    CancellationToken ct = default)
  {
    var (ip, ua) = ExtractClientContext();
    var projectId = ExtractProjectId();
    var isHttp = _httpContextAccessor?.HttpContext is not null;

    var category = AuditClassifier.Categorize(action);
    string? channel = isHttp ? AuditChannel.Http : null;
    string? request = null;
    string? response = null;
    string? error = null;
    AuditHttpSnapshot? http = null;
    string result;

    if (isHttp && _requestContext is not null && _requestContext.IsEligible)
    {
      http = _requestContext.Http;
      request = _requestContext.Request;
      response = _requestContext.Response;
      error = _requestContext.Error;
      result = _requestContext.StatusCode.HasValue
        ? AuditClassifier.ResultFromStatus(_requestContext.StatusCode.Value)
        : AuditClassifier.ResultFromAction(action);
    }
    else
    {
      result = AuditClassifier.ResultFromAction(action);
    }

    try
    {
      var log = AuditLog.Create(
        action: action,
        actorUserId: actorUserId,
        actorEmail: actorEmail,
        targetUserId: targetUserId,
        targetEmail: targetEmail,
        details: details,
        ipAddress: ip,
        userAgent: ua,
        projectId: projectId,
        channel: channel,
        category: category,
        result: result,
        request: request,
        response: response,
        error: error,
        http: http);

      using var write = new CancellationTokenSource(IAuditLogService.WriteTimeout);
      await _repository.AddAsync(log, write.Token);

      if (isHttp && _requestContext is not null)
      {
        _requestContext.RecordedHttpLogId = log.Id.Value.ToString();
        _requestContext.MarkDomainRecorded();
      }
    }
    catch (Exception ex)
    {
      _logger?.LogError(ex, "[AUDIT] falha ao gravar log action={Action} actor={Actor}", action, actorUserId);
    }
  }

  public async Task RecordCliAsync(
    string action,
    string actorUserId,
    string actorEmail,
    string prompt,
    string? output,
    string? error,
    string result,
    IReadOnlyDictionary<string, string>? details = null,
    CancellationToken ct = default)
  {
    var projectId = ExtractProjectId();

    try
    {
      var log = AuditLog.Create(
        action: action,
        actorUserId: actorUserId,
        actorEmail: actorEmail,
        details: details,
        projectId: projectId,
        channel: AuditChannel.Cli,
        category: AuditClassifier.Categorize(action),
        result: result,
        prompt: prompt,
        output: output,
        error: error);

      using var write = new CancellationTokenSource(IAuditLogService.WriteTimeout);
      await _repository.AddAsync(log, write.Token);
    }
    catch (Exception ex)
    {
      _logger?.LogError(ex, "[AUDIT] falha ao gravar log CLI action={Action}", action);
    }
  }

  private Guid? ExtractProjectId()
  {
    var raw = _httpContextAccessor?.HttpContext?.User?.FindFirstValue("projectId");
    return Guid.TryParse(raw, out var g) ? g : (Guid?)null;
  }

  private (string? Ip, string? UserAgent) ExtractClientContext()
  {
    var ctx = _httpContextAccessor?.HttpContext;
    if (ctx == null) return (null, null);

    var ip = ctx.Connection?.RemoteIpAddress?.ToString();
    if (ctx.Request.Headers.TryGetValue("X-Forwarded-For", out var fwd) && !string.IsNullOrWhiteSpace(fwd))
    {
      ip = fwd.ToString().Split(',')[0].Trim();
    }

    string? ua = null;
    if (ctx.Request.Headers.TryGetValue("User-Agent", out var uaValue))
    {
      ua = uaValue.ToString();
      if (ua.Length > 500) ua = ua.Substring(0, 500);
    }

    return (ip, ua);
  }
}
