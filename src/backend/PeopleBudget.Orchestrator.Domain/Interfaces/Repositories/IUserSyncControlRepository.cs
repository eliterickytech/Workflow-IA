using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

/// <summary>Persistencia do controle da Sincronizacao do Ambiente (RIC-197):
/// collection <c>user_sync_control</c>, um doc por <c>userId + projectId</c>
/// (indice unico).</summary>
public interface IUserSyncControlRepository
{
  Task<UserSyncControl?> GetAsync(Guid userId, Guid projectId, CancellationToken ct = default);

  /// <summary>Upsert do documento inteiro (o aggregate e a unidade de escrita).</summary>
  Task SaveAsync(UserSyncControl control, CancellationToken ct = default);
}
