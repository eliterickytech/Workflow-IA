using System.Collections.Concurrent;
using System.Threading.Channels;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Fila em memoria das execucoes; o estado de cada uma vive em <c>db_script_runs</c>. Se o
/// processo cair, o runner marca as que ficaram pela metade como falhas ao subir de novo: uma
/// escrita interrompida nao pode ser retomada as cegas, ela precisa de novo dry-run.
/// </summary>
public sealed class DbScriptRunQueue : IDbScriptRunQueue
{
  /// <summary>Identidade deste processo (maquina e aplicacao): quem enfileira e quem roda. O nome
  /// do assembly de entrada, e nao o do processo: subindo por <c>dotnet X.dll</c>, API e Worker
  /// teriam o mesmo processo <c>dotnet</c>, e um reinicio do Worker fecharia as execucoes da API.</summary>
  public static readonly string HostName =
    $"{Environment.MachineName}:{System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name ?? "unknown"}";

  private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();
  private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _running = new();

  public void Enqueue(Guid runId) => _channel.Writer.TryWrite(runId);

  public ValueTask<Guid> DequeueAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);

  public CancellationToken Register(Guid runId, CancellationToken stopping)
    => _running.GetOrAdd(runId, _ => CancellationTokenSource.CreateLinkedTokenSource(stopping)).Token;

  public void Complete(Guid runId)
  {
    if (_running.TryRemove(runId, out var source)) source.Dispose();
  }

  public bool Cancel(Guid runId)
  {
    if (!_running.TryGetValue(runId, out var source)) return false;
    source.Cancel();
    return true;
  }
}

/// <summary>Sem tempo real (Worker, testes): o andamento fica so no banco.</summary>
public sealed class NullDbScriptRunNotifier : IDbScriptRunNotifier
{
  public Task RunChangedAsync(DbScriptRun run, CancellationToken ct = default) => Task.CompletedTask;
}
