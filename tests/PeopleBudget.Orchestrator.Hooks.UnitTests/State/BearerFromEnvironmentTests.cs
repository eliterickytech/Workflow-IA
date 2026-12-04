using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Shared.Auth;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.State;

/// <summary>
/// O Bearer chega SO pelo ambiente do processo (RIC-260). Substitui
/// <c>PeopleBudgetHomeStateBearerTests</c>, que provava o contrato anterior.
///
/// <para>Ate aqui ele era lido de <c>~/.peoplebudget/sessions/{userId}.env</c>, gravado em
/// texto claro no login. A premissa que autorizava o arquivo — "a aplicacao roda na maquina do
/// proprio usuario" — vale no desktop de uma pessoa e e falsa em VPS multiusuario, que e o
/// destino do produto. O teste que mais importa aqui e o ultimo: com arquivo no disco e sem
/// variavel de ambiente, o resultado tem que ser AUSENCIA de token.</para>
///
/// <para>A leitura por ambiente ja foi origem de bug antes (RIC-136 / RIC-219): quando o
/// login migrou para o Portal, ninguem mais escrevia o cache de ambiente e o token remanescente
/// vencia sem renovacao, fazendo toda chamada desistir em silencio. O que fecha essa porta
/// agora e a EXPIRACAO explicita, provada em <c>ExpiredToken_IsRefused</c>: sem quem emita a
/// variavel a cada spawn, o hook falha dizendo "sessao ausente" em vez de tentar com um token
/// morto.</para>
/// </summary>
[Collection(EnvironmentTokenCollection.Name)]
public class BearerFromEnvironmentTests : IDisposable
{
  private readonly string _home = Path.Combine(
    Path.GetTempPath(), "pb-bearer-" + Guid.NewGuid().ToString("N"));

  private readonly List<string> _touched = [];

  /// <summary>Define uma variavel de ambiente e agenda a limpeza dela.</summary>
  /// <param name="name">Nome da variavel.</param>
  /// <param name="value">Valor, ou null para remover.</param>
  private void Env(string name, string? value)
  {
    _touched.Add(name);
    Environment.SetEnvironmentVariable(name, value);
  }

  public void Dispose()
  {
    foreach (var name in _touched) Environment.SetEnvironmentVariable(name, null);
    try { if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true); }
    catch (Exception) { }
    GC.SuppressFinalize(this);
  }

  private PeopleBudgetHomeState Sut() => new(homeDirectory: _home);

  [Fact]
  public void TokenInTheEnvironment_IsUsed()
  {
    Env(UserSessionFile.TokenKey, "jwt-da-execucao");

    Assert.Equal("jwt-da-execucao", Sut().LoadBearer());
  }

  [Fact]
  public void WithoutTokenInTheEnvironment_ThereIsNoBearer()
  {
    Env(UserSessionFile.TokenKey, null);

    Assert.Null(Sut().LoadBearer());
  }

  [Fact]
  public void ExpiredToken_IsRefused()
  {
    Env(UserSessionFile.TokenKey, "jwt-vencido");
    Env(UserSessionFile.ExpiresAtKey, DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O"));

    Assert.Null(Sut().LoadBearer());
  }

  [Fact]
  public void TokenStillValid_IsAccepted()
  {
    Env(UserSessionFile.TokenKey, "jwt-valido");
    Env(UserSessionFile.ExpiresAtKey, DateTimeOffset.UtcNow.AddHours(1).ToString("O"));

    Assert.Equal("jwt-valido", Sut().LoadBearer());
  }

  /// <summary>
  /// O ponto da RIC-260: um Bearer esquecido em disco por uma versao anterior nao volta a
  /// valer. Enquanto houvesse fallback para arquivo, remover a escrita nao removeria o risco —
  /// os arquivos ja gravados continuariam autenticando.
  /// </summary>
  [Fact]
  public void TokenOnDisk_IsNotAdoptedWhenTheEnvironmentIsEmpty()
  {
    var sessions = Path.Combine(_home, "sessions");
    Directory.CreateDirectory(sessions);
    File.WriteAllText(
      Path.Combine(sessions, $"{Guid.NewGuid():D}.env"),
      $"{UserSessionFile.TokenKey}=jwt-do-arquivo\n");
    Env(UserSessionFile.TokenKey, null);

    Assert.Null(Sut().LoadBearer());
  }
}
