using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.State;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Hooks.UnitTests.State;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests;

/// <summary>
/// Disjuntor da telemetria (RIC-261).
///
/// <para>Antes da consolidacao por evento, cada hook era um processo e pagava seu proprio
/// timeout. Agora os guards do evento correm no MESMO processo, e sem disjuntor um
/// <c>PreToolUse</c> de shell esperaria cinco vezes 2s com a API fora — 10,5s por tool call,
/// medido. Pior: em silencio, porque a telemetria engole toda excecao por contrato. Quem opera
/// so sente a sessao arrastando, sem nada que ligue a lentidao a API parada.</para>
///
/// <para>O que precisa ficar provado: a PRIMEIRA falha desliga o resto. E que uma API saudavel
/// nao e desligada por engano.</para>
/// </summary>
[Collection(EnvironmentTokenCollection.Name)]
public class TelemetryCircuitBreakerTests : IDisposable
{
  private readonly string _home = Path.Combine(
    Path.GetTempPath(), "pb-telemetry-" + Guid.NewGuid().ToString("N"));

  public TelemetryCircuitBreakerTests()
    => Environment.SetEnvironmentVariable(UserSessionFile.TokenKey, "jwt-de-teste");

  public void Dispose()
  {
    Environment.SetEnvironmentVariable(UserSessionFile.TokenKey, null);
    try { if (Directory.Exists(_home)) Directory.Delete(_home, recursive: true); }
    catch (Exception) { }
    GC.SuppressFinalize(this);
  }

  /// <summary>Grava cinco eventos, como um PreToolUse de shell faria.</summary>
  /// <param name="handler">Transporte a observar.</param>
  private void RecordFiveEvents(CountingHandler handler)
  {
    var sink = new OrchestratorTelemetryClient(new PeopleBudgetHomeState(homeDirectory: _home), handler);
    for (var i = 0; i < 5; i++)
      sink.Record($"guard_{i}", "ok", output: null, error: null, DateTimeOffset.UtcNow);
  }

  [Fact]
  public void ApiForaDoAr_SoTentaUmaVez()
  {
    var handler = new CountingHandler(_ => throw new HttpRequestException("conexao recusada"));

    RecordFiveEvents(handler);

    Assert.Equal(1, handler.Attempts);
  }

  /// <summary>Timeout conta como falha: e o caso que produziu os 10,5s medidos.</summary>
  [Fact]
  public void Timeout_TambemAbreODisjuntor()
  {
    var handler = new CountingHandler(_ => throw new TaskCanceledException("timeout"));

    RecordFiveEvents(handler);

    Assert.Equal(1, handler.Attempts);
  }

  [Fact]
  public void ApiSaudavel_RegistraTodosOsEventos()
  {
    var handler = new CountingHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Accepted));

    RecordFiveEvents(handler);

    Assert.Equal(5, handler.Attempts);
  }

  /// <summary>
  /// Resposta de ERRO nao abre o disjuntor: 401 ou 500 chegam rapido e nao custam timeout.
  /// Desligar a telemetria por causa deles perderia registro sem ganhar tempo nenhum.
  /// </summary>
  [Fact]
  public void RespostaDeErro_NaoDesligaATelemetria()
  {
    var handler = new CountingHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized));

    RecordFiveEvents(handler);

    Assert.Equal(5, handler.Attempts);
  }

  /// <summary>Sem Bearer no ambiente nao ha o que enviar — e nem se tenta a rede.</summary>
  [Fact]
  public void SemToken_NaoTocaARede()
  {
    Environment.SetEnvironmentVariable(UserSessionFile.TokenKey, null);
    var handler = new CountingHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Accepted));

    RecordFiveEvents(handler);

    Assert.Equal(0, handler.Attempts);
  }

  /// <summary>Transporte que conta tentativas e devolve o que o teste mandar.</summary>
  /// <param name="respond">Resposta (ou excecao) para cada tentativa.</param>
  private sealed class CountingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
    : HttpMessageHandler
  {
    public int Attempts { get; private set; }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken ct)
    {
      Attempts++;
      return respond(request);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
      Attempts++;
      return Task.FromResult(respond(request));
    }
  }
}
