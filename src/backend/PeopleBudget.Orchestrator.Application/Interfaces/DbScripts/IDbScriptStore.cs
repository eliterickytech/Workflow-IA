using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;

/// <summary>Persistencia de scripts, versoes e execucoes (<c>db_scripts</c>,
/// <c>db_script_versions</c>, <c>db_script_runs</c>).</summary>
public interface IDbScriptStore
{
  Task<IReadOnlyList<DbScript>> ListAsync(Guid projectId, bool includeInactive, CancellationToken ct);
  Task<DbScript?> GetAsync(Guid id, CancellationToken ct);
  Task<DbScript?> GetByKeyAsync(Guid projectId, string key, CancellationToken ct);
  Task InsertAsync(DbScript script, CancellationToken ct);
  Task ReplaceAsync(DbScript script, CancellationToken ct);

  Task InsertVersionAsync(DbScriptVersion version, CancellationToken ct);
  Task<IReadOnlyList<DbScriptVersion>> ListVersionsAsync(Guid scriptId, CancellationToken ct);

  Task InsertRunAsync(DbScriptRun run, CancellationToken ct);
  Task ReplaceRunAsync(DbScriptRun run, CancellationToken ct);
  Task<DbScriptRun?> GetRunAsync(Guid id, CancellationToken ct);
  Task<IReadOnlyList<DbScriptRun>> ListRunsAsync(Guid projectId, Guid? scriptId, int limit, CancellationToken ct);

  /// <summary>Execucoes do processo <paramref name="host"/> que ficaram em fila ou rodando quando ele caiu.</summary>
  Task<IReadOnlyList<DbScriptRun>> ListUnfinishedRunsAsync(string host, CancellationToken ct);
}
