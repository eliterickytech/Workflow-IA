using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Tenta os leitores de sessao EM ORDEM e devolve o primeiro que resolver (RIC-267).
///
/// <para>A ordem nao e arbitraria. O ambiente do processo vem primeiro porque, quando o Portal
/// dispara a CLI, ELE sabe de quem e a execucao — e essa identidade e mais confiavel que a do
/// credencial local, que reflete a conta ativa mais recente daquele projeto. Inverter a ordem faria o
/// hook agir com a identidade errada logo depois de uma troca de usuario.</para>
///
/// <para>Quando nenhum resolve, o diagnostico devolvido reune o motivo de CADA um. Um hook que
/// so diz "sem token" obriga quem opera a adivinhar se faltou login, se o arquivo sumiu ou se a
/// credencial nao abre — e as tres tem conserto diferente.</para>
/// </summary>
public sealed class ChainedUserSessionReader : IUserSessionReader
{
  private readonly IReadOnlyList<IUserSessionReader> _leitores;

  public ChainedUserSessionReader(params IUserSessionReader[] leitores)
  {
    _leitores = leitores;
  }

  public string? GetValidToken()
    => Resolve().Session is { IsValid: true } session ? session.Token : null;

  public UserSessionResolution Resolve()
  {
    var motivos = new List<string>();

    foreach (var leitor in _leitores)
    {
      var resolucao = leitor.Resolve();
      if (resolucao.Session is { IsValid: true })
        return resolucao;

      motivos.Add(resolucao.Diagnostic);
    }

    return new UserSessionResolution(null, string.Join(" | ", motivos));
  }
}
