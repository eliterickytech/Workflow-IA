namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Contador de chamadas de modelo por sessao de harness, zerado a cada prompt do usuario.
/// Cada disparo de hook e um processo novo, entao a contagem precisa viver fora dele.
/// </summary>
public interface IModelCallCounter
{
  /// <summary>Soma uma chamada e devolve o total do prompt corrente. Falha de IO devolve 0.</summary>
  /// <param name="sessionId">Sessao do harness.</param>
  int Increment(string sessionId);

  /// <summary>Zera a contagem da sessao, no inicio de um novo prompt.</summary>
  /// <param name="sessionId">Sessao do harness.</param>
  void Reset(string sessionId);
}
