using PeopleBudget.Orchestrator.Hooks.Domain.Harness;

namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Resposta da pergunta "Deseja utilizar o harness?", guardada por sessao da CLI.
///
/// <para>A chave e o id da sessao que toda CLI manda no payload dos hooks (<c>session_id</c> ou
/// <c>sessionId</c>). Com ela, desligar o harness numa janela nao desliga o de outra aberta ao
/// mesmo tempo. Sessao sem id cai na chave <c>default</c>, a mesma para o comando e para o hook.</para>
/// </summary>
public interface IHarnessModeStore
{
  /// <summary>Modo gravado para a sessao; <see cref="EHarnessMode.Undecided"/> quando nao ha resposta.</summary>
  /// <param name="sessionId">Id da sessao da CLI; nulo usa a chave <c>default</c>.</param>
  EHarnessMode Get(string? sessionId);

  /// <summary>Grava a resposta da sessao.</summary>
  /// <param name="sessionId">Id da sessao da CLI; nulo usa a chave <c>default</c>.</param>
  /// <param name="mode">Modo escolhido.</param>
  void Set(string? sessionId, EHarnessMode mode);
}
