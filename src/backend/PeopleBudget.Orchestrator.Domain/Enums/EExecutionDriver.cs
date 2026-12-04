namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Quem dirige a execucao. Existe porque `Pending` sozinho e ambiguo: e o status de uma
/// execucao **enfileirada** para o worker e tambem o de uma execucao **registrada por
/// tracking**, que na verdade esta sendo conduzida por uma CLI externa viva.
///
/// Sem essa distincao, o worker reivindicaria execucao do modelo B e mataria a orquestracao
/// de quem esta de fato no comando (RIC-119, risco R-02). Heuristica nao serve aqui: erra em
/// silencio e o custo do erro e alto.
/// </summary>
public enum EExecutionDriver
{
  /// <summary>Modelo A: o orquestrador conduz, etapa a etapa, pelo worker de execucao.</summary>
  Worker = 1,

  /// <summary>Execucao local vinculada ao host da API. Workers antigos nao reivindicam este driver.</summary>
  LocalWorker = 3,

  /// <summary>Modelo B: uma CLI externa conduz e apenas reporta por hooks. O worker NUNCA toca.</summary>
  ExternalCli = 2,
}
