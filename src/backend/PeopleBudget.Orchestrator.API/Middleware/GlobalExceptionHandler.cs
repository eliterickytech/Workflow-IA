using FluentValidation;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Middleware;

public sealed class GlobalExceptionHandler
{
  private readonly RequestDelegate _next;
  private readonly ILogger<GlobalExceptionHandler> _logger;

  public GlobalExceptionHandler(RequestDelegate next, ILogger<GlobalExceptionHandler> logger)
  {
    _next = next;
    _logger = logger;
  }

  public async Task InvokeAsync(HttpContext context)
  {
    try
    {
      await _next(context);
    }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
    {
      _logger.LogDebug("Request cancelled by client for {Path}", context.Request.Path);
      if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
      else context.Abort();
    }
    catch (Exception ex) when (context.Response.HasStarted)
    {
      _logger.LogError(ex, "Request failed after response started for {Path}; connection aborted", context.Request.Path);
      context.Abort();
    }
    catch (OperationCanceledException ex)
    {
      _logger.LogWarning(ex, "Server operation cancelled for {Path}", context.Request.Path);
      context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
      await context.Response.WriteAsJsonAsync(new { type = "OperationCancelled", message = "A operacao foi interrompida no servidor. Tente novamente." });
    }
    catch (ValidationException ex)
    {
      _logger.LogWarning(ex, "Validation failed for {Path}", context.Request.Path);
      context.Response.StatusCode = 400;
      await context.Response.WriteAsJsonAsync(new
      {
        type = "ValidationError",
        errors = ex.Errors.Select(e => new { e.PropertyName, e.ErrorMessage })
      });
    }
    catch (AccountLockedException ex)
    {
      _logger.LogWarning(ex, "Account locked for {Path}", context.Request.Path);
      context.Response.StatusCode = 423;
      context.Response.Headers["Retry-After"] =
        Math.Max(1, (int)(ex.LockedUntil - DateTime.UtcNow).TotalSeconds).ToString();
      await context.Response.WriteAsJsonAsync(new
      {
        type = "AccountLocked",
        message = ex.Message,
        lockedUntil = ex.LockedUntil
      });
    }
    catch (RateLimitExceededException ex)
    {
      _logger.LogWarning(ex, "Rate limit exceeded for {Path}", context.Request.Path);
      context.Response.StatusCode = 429;
      context.Response.Headers["Retry-After"] = ex.RetryAfterSeconds.ToString();
      await context.Response.WriteAsJsonAsync(new
      {
        type = "RateLimitExceeded",
        message = ex.Message,
        retryAfterSeconds = ex.RetryAfterSeconds
      });
    }
    catch (SharedCatalogForbiddenException ex)
    {
      _logger.LogWarning(ex, "Shared catalog forbidden for {Path}: {Message}", context.Request.Path, ex.Message);
      context.Response.StatusCode = StatusCodes.Status403Forbidden;
      await context.Response.WriteAsJsonAsync(new { type = "Forbidden", message = ex.Message });
    }
    catch (DbScriptForbiddenException ex)
    {
      _logger.LogWarning(ex, "Db script forbidden for {Path}: {Message}", context.Request.Path, ex.Message);
      context.Response.StatusCode = StatusCodes.Status403Forbidden;
      await context.Response.WriteAsJsonAsync(new { type = "Forbidden", message = ex.Message });
    }
    catch (DuplicateResourceException ex)
    {
      _logger.LogWarning(ex, "Duplicate resource for {Path}: {Message}", context.Request.Path, ex.Message);
      context.Response.StatusCode = StatusCodes.Status409Conflict;
      await context.Response.WriteAsJsonAsync(new
      {
        type = "Conflict",
        message = ex.Message,
        resource = ex.Resource,
        field = ex.Field
      });
    }
    catch (DomainException ex)
    {
      _logger.LogWarning(ex, "Domain error for {Path}: {Message}", context.Request.Path, ex.Message);
      context.Response.StatusCode = ex is AgentNotFoundException or WorkflowNotFoundException or SkillNotFoundException or PromptTemplateNotFoundException ? 404 : 422;
      await context.Response.WriteAsJsonAsync(new { type = "DomainError", message = ex.Message });
    }
    catch (Exception ex) when (DuplicateKeyTranslator.Translate(ex.Message) is { } duplicate)
    {
      _logger.LogWarning(ex, "Duplicate key for {Path}: {Message}", context.Request.Path, duplicate.Message);
      context.Response.StatusCode = StatusCodes.Status409Conflict;
      await context.Response.WriteAsJsonAsync(new
      {
        type = "Conflict",
        message = duplicate.Message,
        resource = duplicate.Resource,
        field = duplicate.Field
      });
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Unhandled exception for {Path}", context.Request.Path);
      context.Response.StatusCode = 500;
      await context.Response.WriteAsJsonAsync(new { type = "InternalError", message = "An unexpected error occurred." });
    }
  }
}
