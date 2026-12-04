using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;

/// <summary>Cadastro e execucao de scripts de banco. Usado pelo Portal e pelas tools
/// <c>db_script_*</c>; as regras (acesso, ambiente, dry-run antes de gravar) moram aqui.</summary>
public interface IDbScriptService
{
  Task<IReadOnlyList<DbScript>> ListAsync(Guid projectId, bool includeInactive, CancellationToken ct);
  Task<DbScript> GetAsync(Guid projectId, string idOrKey, CancellationToken ct);
  Task<DbScript> CreateAsync(Guid projectId, DbScriptInput input, DbScriptActor actor, CancellationToken ct);
  Task<DbScript> UpdateAsync(Guid projectId, Guid id, DbScriptInput input, DbScriptActor actor, CancellationToken ct);
  Task DeactivateAsync(Guid projectId, Guid id, DbScriptActor actor, CancellationToken ct);
  Task<IReadOnlyList<DbScriptVersion>> ListVersionsAsync(Guid projectId, Guid id, CancellationToken ct);

  /// <summary>Valida o pedido, grava a execucao em fila e devolve logo; o trabalho roda em
  /// background.</summary>
  Task<DbScriptRun> StartRunAsync(DbScriptRunRequest request, DbScriptActor actor, CancellationToken ct);
  Task<DbScriptRun> GetRunAsync(Guid projectId, Guid runId, CancellationToken ct);
  Task<IReadOnlyList<DbScriptRun>> ListRunsAsync(Guid projectId, Guid? scriptId, int limit, CancellationToken ct);

  /// <summary>Espera o progresso chegar ao proximo multiplo de <paramref name="stepPercent"/>, ou
  /// a execucao terminar, ou o tempo acabar; devolve o estado do momento.</summary>
  Task<DbScriptRun> WaitRunAsync(Guid projectId, Guid runId, int stepPercent, TimeSpan timeout, CancellationToken ct);
  Task<DbScriptRun> CancelRunAsync(Guid projectId, Guid runId, DbScriptActor actor, CancellationToken ct);
}

/// <summary>Fila das execucoes: o servico enfileira, o runner em background consome.</summary>
public interface IDbScriptRunQueue
{
  void Enqueue(Guid runId);
  ValueTask<Guid> DequeueAsync(CancellationToken ct);

  /// <summary>Token de cancelamento da execucao em curso; o runner registra ao comecar.</summary>
  CancellationToken Register(Guid runId, CancellationToken stopping);
  void Complete(Guid runId);

  /// <summary>Pede o cancelamento; false quando a execucao nao esta rodando neste processo.</summary>
  bool Cancel(Guid runId);
}

/// <summary>Executa uma execucao ja gravada em fila. Chamado pelo runner em background.</summary>
public interface IDbScriptExecutor
{
  Task ExecuteAsync(Guid runId, CancellationToken ct);
}

/// <summary>Publica o andamento da execucao em tempo real (SignalR na API; no-op fora dela).</summary>
public interface IDbScriptRunNotifier
{
  Task RunChangedAsync(DbScriptRun run, CancellationToken ct = default);
}
