using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Le a sessao do usuario do AMBIENTE do processo, nunca do disco (RIC-260).
///
/// <para>Quem dispara a CLI injeta as variaveis em <c>ProcessStartInfo.Environment</c>; o
/// <c>ma-hooks</c>, processo neto, herda. E o mesmo mecanismo usado para os PATs de Jira e
/// Azure DevOps: o segredo nao toca o disco em nenhum momento. O token da propria aplicacao
/// era a excecao que faltava.</para>
///
/// <para>Substitui o <c>FileUserSessionReader</c>, que lia
/// <c>~/.peoplebudget/sessions/{userId}.env</c> — arquivo com Bearer JWT em texto claro. A
/// premissa da RIC-136 que autorizava isso ("a aplicacao roda na maquina do proprio usuario,
/// a protecao e a permissao do arquivo") vale no desktop de uma pessoa e e falsa em VPS
/// multiusuario, que e o destino do produto.</para>
///
/// <para><b>Nao ha fallback para arquivo.</b> Fallback silencioso reintroduziria a credencial
/// em disco no primeiro caminho que esquecesse de injetar o ambiente — e o modo de falha
/// seria invisivel, porque tudo continuaria funcionando. A ausencia e reportada com a razao,
/// para que o diagnostico aponte o spawn e nao a autenticacao.</para>
/// </summary>
public sealed class EnvironmentUserSessionReader : IUserSessionReader
{
  private const string Origin = "ambiente do processo";

  public string? GetValidToken()
  {
    var resolution = Resolve();
    return resolution.Session is { IsValid: true } session ? session.Token : null;
  }

  public UserSessionResolution Resolve()
  {
    var token = Read(UserSessionFile.TokenKey);
    if (token is null)
      return new UserSessionResolution(null,
        $"Nenhuma sessao no {Origin}: '{UserSessionFile.TokenKey}' ausente. A sessao precisa "
        + "ser disparada pelo Portal, que injeta a identidade no processo. Terminal aberto a "
        + "mao nao autentica sozinho desde a RIC-260 — o token deixou de ser gravado em disco.");

    if (!Guid.TryParse(Read(UserSessionFile.UserIdKey), out var userId))
      return new UserSessionResolution(null,
        $"Sessao incompleta no {Origin}: '{UserSessionFile.UserIdKey}' ausente ou invalido. "
        + "Sem o dono da sessao o hook agiria sem identidade — recusado de proposito.");

    DateTimeOffset? expiresAt = DateTimeOffset.TryParse(Read(UserSessionFile.ExpiresAtKey), out var parsed)
      ? parsed
      : null;

    var session = new UserSession(userId, token, expiresAt, Read(UserSessionFile.EmailKey), Origin);

    return session.IsValid
      ? new UserSessionResolution(session, $"Sessao de {userId} resolvida do {Origin}.")
      : new UserSessionResolution(null,
          $"Sessao de {userId} expirada em {expiresAt:O}. Refaca o login no Portal.");
  }

  private static string? Read(string key)
  {
    var value = Environment.GetEnvironmentVariable(key);
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }
}
