using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Models.Scoping;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Rag;

/// <summary>
/// Leitura das memorias de execucao (<c>rag_execution_memories</c>) para a tela do Portal.
/// Quem escreve e o <c>MemoryDistiller</c>, ao fim de cada execucao do MAF; a curadoria
/// (aprovar, descartar, restaurar) passa pelo <see cref="IRagMemoryCurator"/>.
/// </summary>
public interface IExecutionMemoryReader
{
  /// <summary>Memorias do escopo, da mais recente para a mais antiga, incluindo as descartadas.</summary>
  /// <param name="scope">Escopo de projeto efetivo. Memoria sem execucao de projeto conhecido
  /// so aparece no escopo sem corte (<see cref="ProjectScope.All"/>).</param>
  /// <param name="limit">Quantidade maxima devolvida.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<ExecutionMemoryRecord>> ListAsync(ProjectScope scope, int limit, CancellationToken ct = default);

  /// <summary>Uma memoria pelo id, ligada a execucao de origem; nula quando nao existe.</summary>
  /// <param name="id">Id da memoria.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<ExecutionMemoryRecord?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
