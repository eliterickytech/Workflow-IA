using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Domain.Exceptions;
namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>Hub da Sincronizacao do Ambiente (RIC-197), no padrao do PreflightHub:
/// o cliente invoca <see cref="Run"/> e recebe eventos <c>SyncProgress</c>
/// (processo, status, item corrente, N de M) no proprio caller — e o que alimenta o
/// contador assertivo da tela. Somente o Administrador Global seleciona outro projeto.</summary>
[Authorize]
public sealed class EnvironmentSyncHub : Hub
{
  private readonly IEnvironmentSyncService _sync;

  private readonly ICurrentUserService _currentUser;
  public EnvironmentSyncHub(IEnvironmentSyncService sync, ICurrentUserService currentUser) { _sync = sync; _currentUser = currentUser; }

  public Task<SyncStateDto> Run(string? key) => RunCore(key, null);

  public Task<SyncStateDto> RunProject(string? key, Guid selectedProjectId) => RunCore(key, selectedProjectId);

  private async Task<SyncStateDto> RunCore(string? key, Guid? selectedProjectId)
  {
    var principal = Context.User
      ?? throw new HubException("Sessao sem usuario autenticado.");
    if (!Guid.TryParse(principal.GetUserId(), out var userId))
      throw new HubException("Sessao sem usuario valido.");
    var ct = Context.ConnectionAborted;
    Guid projectId;
    try { projectId = await SynchronizationProjectScope.ResolveAsync(_currentUser, selectedProjectId, ct); }
    catch (DomainException ex) { throw new HubException(ex.Message); }
    return await _sync.RunAsync(
      userId, projectId,
      string.IsNullOrWhiteSpace(key) ? null : key,
      ev => Clients.Caller.SendAsync("SyncProgress", ev, ct),
      ct);
  }
}
