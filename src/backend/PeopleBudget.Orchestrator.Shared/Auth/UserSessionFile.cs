namespace PeopleBudget.Orchestrator.Shared.Auth;

/// <summary>
/// Convencao do arquivo de sessao do usuario (RIC-136) — fonte unica compartilhada
/// entre quem ESCREVE (backend, no login do Portal) e quem LE (worker e ma-hooks).
///
/// Antes da RIC-136 os hooks autenticavam sozinhos, com usuario e senha em variavel de
/// ambiente, caindo num admin padrao compartilhado. Agora quem autentica e o Portal: o
/// login materializa <c>~/.peoplebudget/sessions/{userId}.env</c> e os processos externos
/// apenas leem a sessao do usuario logado.
///
/// A resolucao de QUAL sessao usar e deliberadamente explicita — nunca "o arquivo mais
/// recente", que agiria com a identidade errada apos uma troca de usuario:
/// <list type="number">
///   <item>env <see cref="SessionUserEnvVar"/>, injetado pelo backend no spawn da CLI;</item>
///   <item>ponteiro <see cref="CurrentPointerFileName"/>, para terminal aberto a mao;</item>
///   <item>falha explicita mandando logar no Portal.</item>
/// </list>
///
/// O conteudo NAO e cifrado, por decisao registrada na RIC-136: a aplicacao roda na
/// maquina do proprio usuario. A protecao e a permissao do arquivo (icacls / chmod 600).
/// </summary>
public static class UserSessionFile
{
  /// <summary>Diretorio raiz das sessoes, relativo ao home do usuario do sistema.</summary>
  public const string RootDirectoryName = ".peoplebudget";

  /// <summary>Subdiretorio que guarda um arquivo por usuario da aplicacao.</summary>
  public const string SessionsDirectoryName = "sessions";

  /// <summary>Ponteiro para o Guid da sessao corrente da maquina (uma linha).</summary>
  public const string CurrentPointerFileName = "current";

  /// <summary>Env que informa ao processo filho de quem e a sessao. Tem precedencia
  /// sobre o ponteiro: quem spawna sabe o dono da execucao e nao precisa adivinhar.</summary>
  public const string SessionUserEnvVar = "PEOPLEBUDGET_SESSION_USER";

  /// <summary>Chave do Bearer JWT dentro do arquivo.</summary>
  public const string TokenKey = "PEOPLEBUDGET_TOKEN";

  /// <summary>Chave da expiracao do token (ISO 8601).</summary>
  public const string ExpiresAtKey = "PEOPLEBUDGET_TOKEN_EXPIRES_AT";

  /// <summary>Chave do email da identidade logada (diagnostico).</summary>
  public const string EmailKey = "PEOPLEBUDGET_USER_EMAIL";

  /// <summary>Chave do Guid do usuario — permite detectar arquivo de outra pessoa.</summary>
  public const string UserIdKey = "PEOPLEBUDGET_USER_ID";

  /// <summary>Diretorio de sessoes: <c>{home}/.peoplebudget/sessions</c>.</summary>
  public static string SessionsDirectory(string home)
    => Path.Combine(home, RootDirectoryName, SessionsDirectoryName);

  /// <summary>Arquivo da sessao de um usuario: <c>{sessions}/{userId}.env</c>.</summary>
  public static string SessionPath(string home, Guid userId)
    => Path.Combine(SessionsDirectory(home), $"{userId:D}.env");

  /// <summary>Caminho do ponteiro da sessao corrente.</summary>
  public static string CurrentPointerPath(string home)
    => Path.Combine(SessionsDirectory(home), CurrentPointerFileName);

  /// <summary>Home do usuario do sistema operacional.</summary>
  public static string DefaultHome()
    => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
}
