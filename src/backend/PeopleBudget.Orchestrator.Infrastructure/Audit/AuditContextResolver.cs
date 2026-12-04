using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Audit;

/// <summary>
/// Resolve o que o contexto HTTP do audit log so obtem lendo o banco: o nome do alvo e a ISSUE
/// de origem. Ordem da origem: execucao citada (rota, query ou corpo) -> a ISSUE dela
/// (<c>ActivityName = "RIC-282 - Titulo"</c>); sem ISSUE na execucao, a atividade dela ou a
/// citada pela chamada (<c>Code</c> + <c>Title</c>).
///
/// <para>Desempenho: os hook-events chegam varias vezes por minuto para a MESMA execucao. Cada
/// entidade lida fica em <see cref="IMemoryCache"/> por <see cref="CacheTtl"/>, inclusive a
/// ausencia (id que nao existe nao vira consulta a cada chamada). Dois minutos bastam: chave e
/// titulo de ISSUE quase nunca mudam, e um rotulo velho por dois minutos nao compromete a trilha.
/// Falha de leitura vira log e o campo fica sem resolver — a auditoria nunca derruba a chamada.</para>
/// </summary>
public sealed class AuditContextResolver : IAuditContextResolver
{
  /// <summary>Validade de uma entidade lida no cache.</summary>
  public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(2);

  private const string CachePrefix = "audit:ref:";

  private readonly IMemoryCache _cache;
  private readonly IWorkflowExecutionRepository _executions;
  private readonly IActivityRepository _activities;
  private readonly IAgentRepository _agents;
  private readonly IUserRepository _users;
  private readonly IProjectRepository _projects;
  private readonly IWorkflowRepository _workflows;
  private readonly ILogger<AuditContextResolver>? _logger;

  public AuditContextResolver(
    IMemoryCache cache,
    IWorkflowExecutionRepository executions,
    IActivityRepository activities,
    IAgentRepository agents,
    IUserRepository users,
    IProjectRepository projects,
    IWorkflowRepository workflows,
    ILogger<AuditContextResolver>? logger = null)
  {
    _cache = cache;
    _executions = executions;
    _activities = activities;
    _agents = agents;
    _users = users;
    _projects = projects;
    _workflows = workflows;
    _logger = logger;
  }

  /// <summary>Entidade lida, reduzida ao que a auditoria usa.</summary>
  private sealed record EntityRef(
    string? Label,
    string? IssueKey = null,
    string? IssueTitle = null,
    string? ExecutionId = null,
    string? ActivityId = null);

  public async Task<AuditHttpSnapshot> EnrichAsync(
    AuditHttpSnapshot http,
    string? requestBody,
    string? responseBody,
    CancellationToken ct = default)
  {
    try
    {
      var result = FromBodies(http, requestBody, responseBody);
      result = await ResolveOriginAsync(result, ct);
      return await ResolveTargetLabelAsync(result, ct);
    }
    catch (OperationCanceledException)
    {
      return http;
    }
    catch (Exception ex)
    {
      _logger?.LogWarning(ex, "[AUDIT] contexto da chamada nao resolvido path={Path}", http.Path);
      return http;
    }
  }

  /// <summary>
  /// O que os corpos ja dizem, sem banco: perfil de quem entra (login), id e nome da entidade
  /// criada (resposta), execucao/atividade citadas no corpo (os hook-events globais mandam
  /// <c>executionId</c>).
  /// </summary>
  internal static AuditHttpSnapshot FromBodies(AuditHttpSnapshot http, string? requestBody, string? responseBody)
  {
    var result = http;

    if (result.ActorRoles is not { Count: > 0 })
    {
      var roles = AuditHttpInference.RolesFromLoginResponse(responseBody);
      if (roles.Count > 0) result = result with { ActorRoles = roles };
    }

    var isAuth = result.RouteTemplate?.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase) == true;
    if (isAuth && result.TargetType == "user")
    {
      result = result with
      {
        TargetId = result.TargetId ?? AuditHttpInference.JsonString(responseBody, "user", "id"),
        TargetLabel = result.TargetLabel
                      ?? AuditHttpInference.JsonString(responseBody, "user", "email")
                      ?? AuditHttpInference.JsonString(requestBody, "email"),
      };
    }
    else if (result.TargetType is not null && result.TargetId is null)
    {
      var createdId = AuditHttpInference.JsonString(responseBody, "id");
      if (createdId is not null)
        result = result with
        {
          TargetId = createdId,
          TargetLabel = result.TargetLabel ?? AuditHttpInference.LabelFromJson(responseBody),
        };
    }
    else if (result.TargetId is not null && result.TargetLabel is null
             && string.Equals(AuditHttpInference.JsonString(responseBody, "id"), result.TargetId, StringComparison.OrdinalIgnoreCase))
    {
      result = result with { TargetLabel = AuditHttpInference.LabelFromJson(responseBody) };
    }

    return result with
    {
      OriginExecutionId = result.OriginExecutionId ?? AuditHttpInference.JsonString(requestBody, "executionId"),
      OriginActivityId = result.OriginActivityId ?? AuditHttpInference.JsonString(requestBody, "activityId"),
    };
  }

  private async Task<AuditHttpSnapshot> ResolveOriginAsync(AuditHttpSnapshot http, CancellationToken ct)
  {
    if (!string.IsNullOrWhiteSpace(http.OriginIssueKey)) return http;

    EntityRef? origin = null;
    if (Guid.TryParse(http.OriginExecutionId, out var executionId))
      origin = await ExecutionAsync(executionId, ct);

    if (origin?.IssueKey is null && Guid.TryParse(origin?.ActivityId ?? http.OriginActivityId, out var activityId))
    {
      var activity = await ActivityAsync(activityId, ct);
      if (activity is not null)
        origin = activity with { ExecutionId = origin?.ExecutionId ?? activity.ExecutionId };
    }

    if (origin is null) return http;
    return http with
    {
      OriginIssueKey = origin.IssueKey,
      OriginIssueTitle = origin.IssueTitle,
      OriginExecutionId = http.OriginExecutionId ?? origin.ExecutionId,
      OriginActivityId = http.OriginActivityId ?? origin.ActivityId,
    };
  }

  private async Task<AuditHttpSnapshot> ResolveTargetLabelAsync(AuditHttpSnapshot http, CancellationToken ct)
  {
    if (!string.IsNullOrWhiteSpace(http.TargetLabel) || !Guid.TryParse(http.TargetId, out var id))
      return http;

    var entity = http.TargetType switch
    {
      "execution" => await ExecutionAsync(id, ct),
      "activity" => await ActivityAsync(id, ct),
      "agent" => await CachedAsync("agent", id, async () =>
        await _agents.GetByIdAsync(new AgentId(id), ct) is { } a ? new EntityRef(a.Name) : null),
      "user" => await CachedAsync("user", id, async () =>
        await _users.GetByIdAsync(new UserId(id), ct) is { } u ? new EntityRef(NullIfBlank(u.PrimaryEmail)) : null),
      "project" => await CachedAsync("project", id, async () =>
        await _projects.GetByIdAsync(new ProjectId(id), ct) is { } p ? new EntityRef(p.Name) : null),
      "workflow" => await CachedAsync("workflow", id, async () =>
        await _workflows.GetByIdAsync(new WorkflowId(id), ct) is { } w ? new EntityRef(w.Name) : null),
      _ => null,
    };

    return entity?.Label is { Length: > 0 } label ? http with { TargetLabel = label } : http;
  }

  private Task<EntityRef?> ExecutionAsync(Guid id, CancellationToken ct)
    => CachedAsync("execution", id, async () =>
    {
      var execution = await _executions.GetByIdAsync(id, ct);
      if (execution is null) return null;
      var (key, title) = SplitIssue(execution.ActivityName);
      return new EntityRef(
        Label: NullIfBlank(execution.ActivityName) ?? NullIfBlank(execution.WorkflowName),
        IssueKey: key,
        IssueTitle: title,
        ExecutionId: execution.Id.ToString(),
        ActivityId: execution.ActivityId?.ToString());
    });

  private Task<EntityRef?> ActivityAsync(Guid id, CancellationToken ct)
    => CachedAsync("activity", id, async () =>
    {
      var activity = await _activities.GetByIdAsync(new ActivityId(id), ct);
      if (activity is null) return null;
      var code = NullIfBlank(activity.Code);
      var title = NullIfBlank(activity.Title);
      return new EntityRef(
        Label: code is null ? title : title is null ? code : $"{code} - {title}",
        IssueKey: code,
        IssueTitle: title,
        ExecutionId: activity.LastExecutionId?.ToString(),
        ActivityId: id.ToString());
    });

  /// <summary>Le pelo cache; carrega e guarda (inclusive a ausencia) quando nao ha. Falha de
  /// leitura nao entra no cache: a proxima chamada tenta de novo.</summary>
  private async Task<EntityRef?> CachedAsync(string kind, Guid id, Func<Task<EntityRef?>> load)
  {
    var key = $"{CachePrefix}{kind}:{id:N}";
    if (_cache.TryGetValue(key, out EntityRef? hit)) return hit;

    EntityRef? loaded;
    try
    {
      loaded = await load();
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger?.LogWarning(ex, "[AUDIT] {Kind} {Id} nao lido para o contexto da auditoria", kind, id);
      return null;
    }

    _cache.Set(key, loaded, new MemoryCacheEntryOptions
    {
      AbsoluteExpirationRelativeToNow = CacheTtl,
      Size = 1,
    });
    return loaded;
  }

  /// <summary>"RIC-282 - Titulo" -> ("RIC-282", "Titulo"). Sem separador, tudo e a chave.</summary>
  internal static (string? Key, string? Title) SplitIssue(string? activityName)
  {
    if (string.IsNullOrWhiteSpace(activityName)) return (null, null);
    return (
      NullIfBlank(PeopleBudget.Orchestrator.Shared.Git.WorkingBranchName.IssueKeyOf(activityName)),
      NullIfBlank(PeopleBudget.Orchestrator.Shared.Git.WorkingBranchName.IssueTitleOf(activityName)));
  }

  private static string? NullIfBlank(string? value)
    => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
