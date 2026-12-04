using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using MediatR;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Application.Queries.Users;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Web.Services;

/// <summary>
/// Implementacao de <see cref="ICurrentUserService"/> sobre o HttpContext (claims
/// do JWT) + repositorio de usuarios (memberships). Scoped por request; o conjunto
/// de projetos acessiveis e resolvido uma unica vez por request (cache local).
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
  private readonly IHttpContextAccessor _http;
  private readonly ISender _mediator;
  private IReadOnlyCollection<Guid>? _accessibleCache;
  private IReadOnlyCollection<Guid>? _squadScopeCache;
  private bool _squadScopeResolved;
  private IReadOnlyCollection<Guid>? _squadViewScopeCache;
  private bool _squadViewScopeResolved;

  public CurrentUserService(IHttpContextAccessor http, ISender mediator)
  {
    _http = http;
    _mediator = mediator;
  }

  private ClaimsPrincipal? Principal => _http.HttpContext?.User;

  public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

  public Guid? UserId
    => Guid.TryParse(Principal?.GetUserId(), out var g) ? g : null;

  public string? Email => Principal?.GetEmail();

  public Guid? ActiveProjectId
    => Guid.TryParse(Principal?.GetProjectId(), out var g) ? g : null;

  public bool IsProjectAdmin => Principal?.IsAdmin() ?? false;

  public bool IsGlobalAdmin => Principal?.IsGlobalAdmin() ?? false;

  public ERbacProfile? Profile
    => ProfileResolver.FromCode(Principal?.FindFirstValue(ProfileResolver.ProfileClaimType));

  public async Task<IReadOnlyCollection<Guid>?> GetSquadScopeAsync(CancellationToken ct = default)
  {
    if (_squadScopeResolved) return _squadScopeCache;
    _squadScopeResolved = true;

    if (!Profile.IsRestricted()) return _squadScopeCache = null;

    var userId = UserId;
    if (userId is null) return _squadScopeCache = Array.Empty<Guid>();

    return _squadScopeCache = await _mediator.Send(new GetUserSquadIdsQuery(userId.Value), ct);
  }

  /// <summary>
  /// Ordem de resolucao (RIC-235). O perfil restrito e avaliado PRIMEIRO e delega ao
  /// escopo de seguranca: assim a visao dele e literalmente o mesmo conjunto, e nao ha
  /// caminho de codigo em que a visao seja mais ampla que o direito.
  /// </summary>
  public async Task<IReadOnlyCollection<Guid>?> GetSquadViewScopeAsync(CancellationToken ct = default)
  {
    if (_squadViewScopeResolved) return _squadViewScopeCache;
    _squadViewScopeResolved = true;

    if (Profile.IsRestricted())
      return _squadViewScopeCache = await GetSquadScopeAsync(ct);

    if (IsGlobalAdmin) return _squadViewScopeCache = null;

    var userId = UserId;
    if (userId is null) return _squadViewScopeCache = null;

    var squads = await _mediator.Send(new GetUserSquadIdsQuery(userId.Value), ct);
    return _squadViewScopeCache = squads.Count > 0 ? squads : null;
  }

  public async Task<IReadOnlyCollection<Guid>> GetAccessibleProjectIdsAsync(CancellationToken ct = default)
  {
    if (_accessibleCache is not null) return _accessibleCache;

    var userId = UserId;
    if (userId is null) return _accessibleCache = Array.Empty<Guid>();

    _accessibleCache = await _mediator.Send(new GetAccessibleProjectIdsQuery(userId.Value), ct);
    return _accessibleCache;
  }

  public async Task<ProjectScope> GetProjectScopeAsync(Guid? requestedProjectId, CancellationToken ct = default)
  {
    if (IsGlobalAdmin)
      return ProjectScope.Resolve(true, Array.Empty<Guid>(), requestedProjectId);

    var accessible = await GetAccessibleProjectIdsAsync(ct);
    var narrowing = requestedProjectId ?? ActiveProjectId;
    return ProjectScope.Resolve(false, accessible, narrowing);
  }
}
