using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain.Harness;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Shared.Hooks;

namespace PeopleBudget.Orchestrator.Hooks.Application;

/// <summary>
/// Modo do harness da sessao em curso.
///
/// <para>Sessao disparada pelo Portal ou por uma etapa de workflow no Worker e sempre harness
/// ligado, e nao pergunta: ela chega com o token e o papel do agente no ambiente do processo. Sem
/// essa regra o agente de uma etapa pararia esperando uma resposta que ninguem vai dar.</para>
/// </summary>
/// <param name="store">Respostas gravadas por sessao.</param>
/// <param name="environment">Leitura do ambiente do processo; nulo le o ambiente real.</param>
public sealed class HarnessModeResolver(IHarnessModeStore store, Func<string, string?>? environment = null)
{
  private readonly Func<string, string?> _environment = environment ?? Environment.GetEnvironmentVariable;

  /// <summary>True quando a CLI foi disparada pelo Portal ou pelo Worker.</summary>
  public bool IsPortalLaunched
    => !string.IsNullOrWhiteSpace(_environment(CliExecutionRole.AgentEnvVar))
       || !string.IsNullOrWhiteSpace(_environment(UserSessionFile.TokenKey));

  /// <summary>Modo efetivo da sessao.</summary>
  /// <param name="sessionId">Id da sessao vindo do payload do hook.</param>
  public EHarnessMode Resolve(string? sessionId)
    => IsPortalLaunched ? EHarnessMode.On : store.Get(sessionId);
}
