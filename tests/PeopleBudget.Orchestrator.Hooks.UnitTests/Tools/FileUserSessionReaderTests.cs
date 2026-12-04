using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Hooks.UnitTests.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

/// <summary>
/// Resolucao da sessao do usuario (RIC-136). O ponto sensivel e a IDENTIDADE: um erro aqui
/// faz o hook agir como outra pessoa, que e exatamente o que a atividade elimina — por isso
/// os casos de troca de usuario e de arquivo alheio sao cobertos explicitamente.
/// </summary>
[Collection(EnvironmentTokenCollection.Name)]
public class FileUserSessionReaderTests : IDisposable
{
  private readonly string _home = Path.Combine(Path.GetTempPath(), $"pb-session-{Guid.NewGuid():N}");

  public void Dispose()
  {
    try { Directory.Delete(_home, recursive: true); } catch (Exception) { }
    Environment.SetEnvironmentVariable(UserSessionFile.SessionUserEnvVar, null);
  }

  private void WriteSession(Guid userId, DateTimeOffset expiresAt, Guid? declaredUserId = null)
  {
    Directory.CreateDirectory(UserSessionFile.SessionsDirectory(_home));
    File.WriteAllText(UserSessionFile.SessionPath(_home, userId), string.Join('\n',
      $"{UserSessionFile.TokenKey}=jwt-{userId:N}",
      $"{UserSessionFile.ExpiresAtKey}={expiresAt.UtcDateTime:o}",
      $"{UserSessionFile.EmailKey}={userId:N}@x.com",
      $"{UserSessionFile.UserIdKey}={declaredUserId ?? userId:D}"));
  }

  private void WritePointer(Guid userId)
  {
    Directory.CreateDirectory(UserSessionFile.SessionsDirectory(_home));
    File.WriteAllText(UserSessionFile.CurrentPointerPath(_home), userId.ToString("D"));
  }

  [Fact]
  public void Env_var_wins_over_pointer()
  {
    var spawned = Guid.NewGuid();
    var atTheKeyboard = Guid.NewGuid();
    WriteSession(spawned, DateTimeOffset.UtcNow.AddHours(1));
    WriteSession(atTheKeyboard, DateTimeOffset.UtcNow.AddHours(1));
    WritePointer(atTheKeyboard);
    Environment.SetEnvironmentVariable(UserSessionFile.SessionUserEnvVar, spawned.ToString("D"));

    var session = new FileUserSessionReader(_home).Resolve().Session;

    Assert.Equal(spawned, session!.UserId);
  }

  [Fact]
  public void Falls_back_to_pointer_when_env_absent()
  {
    var userId = Guid.NewGuid();
    WriteSession(userId, DateTimeOffset.UtcNow.AddHours(1));
    WritePointer(userId);

    var resolution = new FileUserSessionReader(_home).Resolve();

    Assert.Equal(userId, resolution.Session!.UserId);
    Assert.Contains("sessao corrente", resolution.Diagnostic);
  }

  [Fact]
  public void Without_env_and_pointer_fails_asking_for_portal_login()
  {
    var resolution = new FileUserSessionReader(_home).Resolve();

    Assert.False(resolution.Found);
    Assert.Contains("login no Portal", resolution.Diagnostic);
  }

  /// <summary>
  /// Nunca cair no "arquivo mais recente": sem sessao do usuario pedido, a resposta e falha,
  /// e nao a sessao de outra pessoa que por acaso esta no disco.
  /// </summary>
  [Fact]
  public void Missing_session_for_requested_user_does_not_borrow_another()
  {
    WriteSession(Guid.NewGuid(), DateTimeOffset.UtcNow.AddHours(1));
    var requested = Guid.NewGuid();
    Environment.SetEnvironmentVariable(UserSessionFile.SessionUserEnvVar, requested.ToString("D"));

    var resolution = new FileUserSessionReader(_home).Resolve();

    Assert.False(resolution.Found);
    Assert.Contains(requested.ToString(), resolution.Diagnostic);
  }

  [Fact]
  public void File_declaring_another_user_is_ignored()
  {
    var requested = Guid.NewGuid();
    WriteSession(requested, DateTimeOffset.UtcNow.AddHours(1), declaredUserId: Guid.NewGuid());
    WritePointer(requested);

    var resolution = new FileUserSessionReader(_home).Resolve();

    Assert.False(resolution.Found);
    Assert.Contains("nunca se usa a credencial de outra pessoa", resolution.Diagnostic);
  }

  [Fact]
  public void Expired_session_is_not_usable_and_says_why()
  {
    var userId = Guid.NewGuid();
    WriteSession(userId, DateTimeOffset.UtcNow.AddMinutes(-5));
    WritePointer(userId);

    var reader = new FileUserSessionReader(_home);

    Assert.Null(reader.GetValidToken());
    Assert.Contains("expirou", reader.Resolve().Diagnostic);
  }

  [Fact]
  public void Valid_session_yields_token()
  {
    var userId = Guid.NewGuid();
    WriteSession(userId, DateTimeOffset.UtcNow.AddHours(1));
    WritePointer(userId);

    Assert.Equal($"jwt-{userId:N}", new FileUserSessionReader(_home).GetValidToken());
  }
}
