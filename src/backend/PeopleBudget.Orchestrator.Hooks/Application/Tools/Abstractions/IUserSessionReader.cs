namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Sessao do usuario logado no Portal, lida do disco.</summary>
public sealed record UserSession(
  Guid UserId,
  string Token,
  DateTimeOffset? ExpiresAt,
  string? Email,
  string Path)
{
  /// <summary>Token ainda dentro da validade (margem de 60s para nao usar um que
  /// expira no meio da chamada).</summary>
  public bool IsValid => ExpiresAt is null || ExpiresAt > DateTimeOffset.UtcNow.AddSeconds(60);
}

/// <summary>
/// Resultado da tentativa de resolver a sessao — inclui o PORQUE da falha, porque um
/// hook que so devolve "sem token" obriga quem opera a adivinhar se faltou login, se o
/// arquivo sumiu ou se o token venceu.
/// </summary>
public sealed record UserSessionResolution(UserSession? Session, string Diagnostic)
{
  public bool Found => Session is not null;
}

/// <summary>
/// Le a sessao do usuario logado (RIC-136). O hook NAO autentica mais: quem autentica e
/// o Portal, que materializa <c>~/.peoplebudget/sessions/{userId}.env</c> no login.
///
/// Antes disso o hook fazia login sozinho com usuario e senha de variavel de ambiente,
/// caindo num admin padrao — senha exposta no ambiente e auditoria cega, com todas as
/// acoes saindo com a mesma identidade.
/// </summary>
public interface IUserSessionReader
{
  /// <summary>Sessao resolvida (ou a explicacao da ausencia).</summary>
  UserSessionResolution Resolve();

  /// <summary>Bearer valido do usuario corrente, ou null.</summary>
  string? GetValidToken();
}
