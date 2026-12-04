using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

/// <summary>
/// Le a sessao gravada pelo Portal em <c>~/.peoplebudget/sessions/{userId}.env</c>
/// (RIC-136). Substitui o antigo <c>FileTokenStore</c>, que cacheava um token por
/// AMBIENTE — logo, compartilhado entre pessoas na mesma conta de sistema operacional.
///
/// A resolucao e explicita e nesta ordem:
/// <list type="number">
///   <item><c>PEOPLEBUDGET_SESSION_USER</c> — injetado pelo backend no spawn da CLI, que
///   sabe de quem e a execucao;</item>
///   <item>ponteiro <c>sessions/current</c>, reescrito a cada login — cobre o terminal
///   aberto a mao pelo proprio usuario;</item>
///   <item>nada: a ausencia e reportada com a razao, nunca suprimida.</item>
/// </list>
///
/// Escolher "o arquivo mais recente" foi descartado de proposito: apos uma troca de
/// usuario o hook agiria com a identidade errada — o problema que a RIC-136 elimina.
/// </summary>
public sealed class FileUserSessionReader(string? home = null) : IUserSessionReader
{
  private readonly string _home = home ?? UserSessionFile.DefaultHome();

  public string? GetValidToken()
  {
    var resolution = Resolve();
    return resolution.Session is { IsValid: true } session ? session.Token : null;
  }

  public UserSessionResolution Resolve()
  {
    var (userId, origin) = ResolveUserId();
    if (userId is null)
      return new UserSessionResolution(null,
        "Nenhuma sessao ativa nesta maquina. Faca login no Portal para que worker e hooks "
        + "possam agir com a sua identidade.");

    var path = UserSessionFile.SessionPath(_home, userId.Value);
    if (!File.Exists(path))
      return new UserSessionResolution(null,
        $"Sessao do usuario {userId} ({origin}) nao encontrada em '{path}'. "
        + "Faca login no Portal.");

    var values = ReadPairs(path);
    if (values is null)
      return new UserSessionResolution(null,
        $"Sessao em '{path}' nao pode ser lida. Faca login no Portal para regrava-la.");

    var token = Value(values, UserSessionFile.TokenKey);
    if (string.IsNullOrWhiteSpace(token))
      return new UserSessionResolution(null,
        $"Sessao em '{path}' nao contem token. Faca login no Portal.");

    var declared = Value(values, UserSessionFile.UserIdKey);
    if (Guid.TryParse(declared, out var declaredUserId) && declaredUserId != userId.Value)
      return new UserSessionResolution(null,
        $"Sessao em '{path}' pertence a {declaredUserId}, e nao a {userId}. "
        + "Arquivo ignorado — nunca se usa a credencial de outra pessoa.");

    DateTimeOffset? expiresAt = DateTimeOffset.TryParse(
      Value(values, UserSessionFile.ExpiresAtKey), out var parsed) ? parsed : null;

    var session = new UserSession(
      userId.Value, token!, expiresAt, Value(values, UserSessionFile.EmailKey), path);

    return session.IsValid
      ? new UserSessionResolution(session, $"Sessao de {session.Email ?? userId.ToString()} ({origin}).")
      : new UserSessionResolution(null,
        $"Sessao de {session.Email ?? userId.ToString()} expirou em {expiresAt:o}. "
        + "Faca login no Portal novamente.");
  }

  /// <summary>Guid do usuario corrente + de onde ele veio (para a mensagem de erro).</summary>
  private (Guid? UserId, string Origin) ResolveUserId()
  {
    var fromEnv = Environment.GetEnvironmentVariable(UserSessionFile.SessionUserEnvVar);
    if (Guid.TryParse(fromEnv, out var injected))
      return (injected, $"informado pelo orquestrador em {UserSessionFile.SessionUserEnvVar}");

    try
    {
      var pointer = UserSessionFile.CurrentPointerPath(_home);
      if (File.Exists(pointer) && Guid.TryParse(File.ReadAllText(pointer).Trim(), out var current))
        return (current, "sessao corrente da maquina");
    }
    catch (Exception)
    {
    }

    return (null, "nenhuma origem");
  }

  private static Dictionary<string, string>? ReadPairs(string path)
  {
    try
    {
      var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var line in File.ReadAllLines(path))
      {
        var separator = line.IndexOf('=');
        if (separator <= 0) continue;
        pairs[line[..separator].Trim()] = line[(separator + 1)..].Trim();
      }
      return pairs;
    }
    catch (Exception)
    {
      return null;
    }
  }

  private static string? Value(Dictionary<string, string> pairs, string key)
    => pairs.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
}
