using PeopleBudget.Orchestrator.Application.Models.Rag;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Fila de indexacao RAG por evento (RIC-148). O produtor enfileira quando os artefatos
/// sao sincronizados (Synced); um consumidor em background indexa e fecha o gate RagDone,
/// liberando a limpeza — sem bloquear o agente. Mesmo padrao Channel do IEmailQueue.
/// </summary>
public interface IRagIndexingQueue
{
  ValueTask EnqueueAsync(RagIndexingJob job, CancellationToken ct = default);
}
