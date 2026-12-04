using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
namespace PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;

/// <summary>Sincronizacao do Ambiente (RIC-197): projeta o conhecimento do banco
/// para os arquivos do disco, por usuario+projeto, gerando APENAS o que o usuario
/// tem liberado. Direcao unica banco -&gt; disco; diffs por contentHash.</summary>
public interface IEnvironmentSyncService
{
  Task<SyncStateDto> GetStateAsync(Guid userId, Guid projectId, CancellationToken ct = default, bool includeCatalog = false);

  /// <summary>Roda o sync completo (<paramref name="onlyKey"/> null) ou re-executa um
  /// unico processo. <paramref name="onProgress"/> recebe os eventos por item.</summary>
  Task<SyncStateDto> RunAsync(
    Guid userId,
    Guid projectId,
    string? onlyKey = null,
    Func<SyncProgressEvent, Task>? onProgress = null,
    CancellationToken ct = default);
}
