using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.API.Middleware;

/// <summary>
/// Captura request/response das rotas HTTP mutantes ou com falha/negacao e as
/// disponibiliza para a trilha de auditoria. O payload e anexado ao evento de
/// dominio gravado durante a requisicao (via IAuditRequestContext); quando a
/// acao elegivel nao gerou evento de dominio, um evento http fallback e gravado.
/// Segredos sao redigidos (JSON de forma estrutural e recursiva) e cada payload e
/// limitado a <see cref="AuditPayload.MaxLength"/> no aggregate AuditLog.
///
/// <para>Contexto gravado junto (<see cref="AuditHttpSnapshot"/>): caminho real com os ids
/// (o action guarda a rota normalizada, que agrupa mas nao diz QUAL execucao foi tocada),
/// query redigida, status, duracao, perfil do ator, alvo e a ISSUE de origem. O que sai da
/// rota e dos claims e montado ANTES do pipeline, para o evento de dominio ja nascer com ele;
/// nome do alvo e ISSUE exigem banco e sao resolvidos depois, com cache
/// (<see cref="IAuditContextResolver"/>).</para>
///
/// <para>Resposta: o corpo segue direto para o cliente (<see cref="AuditResponseTeeStream"/>) e
/// so uma copia limitada fica para a auditoria, apenas de JSON sem anexo — SSE, download e
/// streaming nao sao segurados nem copiados. Rotas de stream conhecidas e pedidos com
/// <c>Accept: text/event-stream</c> nem passam pela copia; <c>/hubs</c> (SignalR) e websocket
/// ficam fora da auditoria.</para>
///
/// <para>Hook-events (POST /api/executions/{id}/hook-events, o endpoint mais frequente): request
/// e response sao gravados como nas demais rotas, com o mesmo teto de 16 KB por campo. O corpo e
/// pequeno (hook, status, saida curta) e e justamente o que responde "o que este hook bloqueou";
/// o custo por evento e uma copia de ate <see cref="CaptureLimit"/> bytes e um parse JSON, e a
/// ISSUE da execucao vem do cache. Se o volume pesar, o corte certo e uma lista de rotas sem
/// payload aqui, nao desligar a auditoria da rota.</para>
///
/// <para>A gravacao acontece depois de a resposta ser enviada, entao nao pode usar o
/// <c>RequestAborted</c>: o cliente que ja recebeu a resposta fecha a conexao e o token
/// cancelaria a escrita. O prazo e o da propria gravacao (<see cref="IAuditLogService.WriteTimeout"/>),
/// que cobre tambem a resolucao do contexto; falha vira log e nunca derruba a requisicao.</para>
/// </summary>
public sealed class AuditCaptureMiddleware
{
  /// <summary>Quanto de cada corpo e lido para a redacao estrutural. JSON cortado e omitido
  /// por AuditPayload, preservando o restante do contexto sem expor segredos parciais.</summary>
  internal const int CaptureLimit = 64 * 1024;

  private static readonly string[] SkipPrefixes =
  {
    "/health", "/swagger", "/docs", "/hubs", "/favicon", "/api/audit-logs"
  };

  private static readonly string[] StreamingMarkers =
  {
    "/stream", "/sse", "/download", "/events/live"
  };

  private readonly RequestDelegate _next;

  public AuditCaptureMiddleware(RequestDelegate next) => _next = next;

  public async Task InvokeAsync(
    HttpContext context,
    IAuditRequestContext auditContext,
    ILogger<AuditCaptureMiddleware> logger)
  {
    var path = context.Request.Path.Value ?? string.Empty;
    if (context.WebSockets.IsWebSocketRequest || ShouldSkip(path))
    {
      await _next(context);
      return;
    }

    var method = context.Request.Method;
    var mutating = HttpMethods.IsPost(method) || HttpMethods.IsPut(method)
                   || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);
    var started = Stopwatch.GetTimestamp();

    var requestBody = await CaptureRequestAsync(context.Request);
    auditContext.Http = Describe(context, method, path);
    if (mutating)
    {
      auditContext.IsEligible = true;
      auditContext.Request ??= requestBody;
    }

    Stream? originalBody = null;
    AuditResponseTeeStream? tee = null;
    if (CanCopyResponse(context, path))
    {
      originalBody = context.Response.Body;
      tee = new AuditResponseTeeStream(originalBody, () => ShouldCaptureResponse(context.Response, mutating), CaptureLimit);
      context.Response.Body = tee;
    }

    Exception? failure = null;
    try
    {
      await _next(context);
    }
    catch (Exception ex)
    {
      failure = ex;
      throw;
    }
    finally
    {
      string? responseBody = null;
      if (tee is not null && originalBody is not null)
      {
        responseBody = tee.CapturedText();
        context.Response.Body = originalBody;
        await tee.DisposeAsync();
      }

      var status = failure is not null ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
      var eligible = mutating || status >= 400;
      if (eligible)
      {
        auditContext.IsEligible = true;
        auditContext.Request ??= requestBody;
        auditContext.Response ??= responseBody;
        auditContext.StatusCode = status;
        if (status >= 400)
          auditContext.Error ??= failure?.Message ?? responseBody ?? $"HTTP {status}";
      }

      var elapsed = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
      auditContext.Http = (auditContext.Http ?? Describe(context, method, path)) with
      {
        StatusCode = status,
        DurationMs = elapsed,
      };

      await FinalizeAsync(context, auditContext, method, path, requestBody, responseBody, status, logger);
    }
  }

  /// <summary>
  /// O que a requisicao ja diz, sem banco: metodo, caminho real, rota normalizada, query,
  /// perfil pelos claims, alvo pela rota e execucao/atividade citadas na rota ou na query.
  /// </summary>
  internal static AuditHttpSnapshot Describe(HttpContext context, string method, string path)
  {
    var query = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null;
    var (targetType, targetId) = AuditHttpInference.TargetFromRoute(path);
    var authenticated = context.User?.Identity?.IsAuthenticated == true;

    return new AuditHttpSnapshot
    {
      Method = method,
      Path = path,
      RouteTemplate = AuditHttpInference.NormalizeRoute(path),
      QueryString = query,
      ActorRoles = authenticated ? AuditHttpInference.RolesFromClaims(context.User!.Claims) : null,
      TargetType = targetType,
      TargetId = targetId,
      OriginExecutionId = AuditHttpInference.IdFromRoute(path, "executions")
                          ?? AuditHttpInference.QueryValue(query, "executionId"),
      OriginActivityId = AuditHttpInference.IdFromRoute(path, "activities")
                         ?? AuditHttpInference.QueryValue(query, "activityId"),
    };
  }

  private static async Task FinalizeAsync(
    HttpContext context,
    IAuditRequestContext auditContext,
    string method,
    string path,
    string? requestBody,
    string? responseBody,
    int status,
    ILogger logger)
  {
    try
    {
      if (!auditContext.IsEligible) return;

      using var write = new CancellationTokenSource(IAuditLogService.WriteTimeout);

      var resolver = context.RequestServices.GetService<IAuditContextResolver>();
      if (resolver is not null && auditContext.Http is { } http)
        auditContext.Http = await resolver.EnrichAsync(http, requestBody, responseBody, write.Token);

      if (auditContext.RecordedHttpLogId is { Length: > 0 } id)
      {
        var repo = context.RequestServices.GetService<IAuditLogRepository>();
        if (repo is not null)
        {
          var error = status >= 400 ? auditContext.Error ?? responseBody ?? $"HTTP {status}" : null;
          await repo.SetHttpResponseAsync(id, responseBody, error, status, auditContext.Http, write.Token);
        }
        return;
      }

      if (!auditContext.DomainRecorded)
      {
        var svc = context.RequestServices.GetService<IAuditLogService>();
        if (svc is null) return;
        var (actorId, actorEmail) = ResolveActor(context);
        var action = $"http {method.ToLowerInvariant()} {AuditHttpInference.NormalizeRoute(path)}";
        await svc.RecordAsync(action, actorId, actorEmail);
      }
    }
    catch (Exception ex)
    {
      logger.LogError(ex, "[AUDIT] falha ao finalizar captura HTTP path={Path}", path);
    }
  }

  /// <summary>Corpo JSON da requisicao, ate <see cref="CaptureLimit"/> caracteres. Outros tipos
  /// (multipart, binario, formulario) nao sao lidos: nao ha o que mostrar e o formulario pode
  /// carregar senha fora do alcance da redacao estrutural.</summary>
  private static async Task<string?> CaptureRequestAsync(HttpRequest request)
  {
    if (request.ContentLength == 0) return null;
    if (!IsJson(request.ContentType)) return null;

    request.EnableBuffering();
    var limit = request.ContentLength is > CaptureLimit ? AuditPayload.MaxLength : CaptureLimit;
    var text = new StringBuilder();
    var chunk = new char[4096];
    using (var reader = new StreamReader(request.Body, Encoding.UTF8, false, 4096, leaveOpen: true))
    {
      int read;
      while (text.Length < limit
             && (read = await reader.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, limit - text.Length)))) > 0)
        text.Append(chunk, 0, read);
    }
    request.Body.Position = 0;
    return text.Length == 0 ? null : text.ToString();
  }

  /// <summary>Copia da resposta: so de JSON sem anexo, e so quando o evento sera gravado
  /// (rota mutante ou falha). Avaliado na primeira escrita, com status e cabecalhos definidos.</summary>
  private static bool ShouldCaptureResponse(HttpResponse response, bool mutating)
  {
    if (!mutating && response.StatusCode < 400) return false;
    if (!IsJson(response.ContentType)) return false;
    var disposition = response.Headers.ContentDisposition.ToString();
    return !disposition.Contains("attachment", StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>Stream/SSE conhecido nem passa pela copia (o tee nao seguraria, mas nao ha o que
  /// auditar num fluxo continuo).</summary>
  private static bool CanCopyResponse(HttpContext context, string path)
  {
    var accept = context.Request.Headers.Accept.ToString();
    if (accept.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase)) return false;
    return !StreamingMarkers.Any(m => path.Contains(m, StringComparison.OrdinalIgnoreCase));
  }

  private static bool ShouldSkip(string path)
    => SkipPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

  private static bool IsJson(string? contentType)
    => !string.IsNullOrEmpty(contentType) && contentType.Contains("json", StringComparison.OrdinalIgnoreCase);

  private static (string ActorId, string ActorEmail) ResolveActor(HttpContext context)
  {
    var user = context.User;
    var id = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value
             ?? user?.FindFirst("nameid")?.Value
             ?? user?.FindFirst("sub")?.Value;
    var email = user?.FindFirst(ClaimTypes.Email)?.Value
                ?? user?.FindFirst("email")?.Value;

    if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(email))
      return ("anonymous", "anonymous");

    return (id ?? email!, email ?? id!);
  }
}
