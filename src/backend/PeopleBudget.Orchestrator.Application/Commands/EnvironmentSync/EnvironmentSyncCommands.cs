using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
namespace PeopleBudget.Orchestrator.Application.Commands.EnvironmentSync;

/// <summary>Estado atual da Sincronizacao do Ambiente do usuario no projeto ativo.</summary>
public record GetSyncStateQuery(Guid UserId, Guid ProjectId, bool IncludeCatalog = false) : IRequest<SyncStateDto>;

/// <summary>Roda o sync completo (OnlyKey null) ou re-executa um unico processo
/// (retry por item da tela). Sem streaming — o progresso ao vivo sai pelo hub.</summary>
public record RunEnvironmentSyncCommand(Guid UserId, Guid ProjectId, string? OnlyKey = null) : IRequest<SyncStateDto>;

public sealed class EnvironmentSyncHandlers :
  IRequestHandler<GetSyncStateQuery, SyncStateDto>,
  IRequestHandler<RunEnvironmentSyncCommand, SyncStateDto>
{
  private readonly IEnvironmentSyncService _service;

  public EnvironmentSyncHandlers(IEnvironmentSyncService service) => _service = service;

  public Task<SyncStateDto> Handle(GetSyncStateQuery query, CancellationToken ct)
    => _service.GetStateAsync(query.UserId, query.ProjectId, ct, query.IncludeCatalog);

  public Task<SyncStateDto> Handle(RunEnvironmentSyncCommand command, CancellationToken ct)
    => _service.RunAsync(command.UserId, command.ProjectId, command.OnlyKey, onProgress: null, ct);
}
