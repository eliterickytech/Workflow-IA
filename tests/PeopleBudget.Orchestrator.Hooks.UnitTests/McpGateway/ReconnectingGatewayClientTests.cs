using System.Net;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.McpGateway;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.McpGateway;

/// <summary>
/// A ponte <c>mcp-proxy</c> sobrevive ao reinicio da API: a sessao MCP vive na memoria da API, e
/// sem reconexao toda tool do gateway falhava ate o harness ser reaberto.
/// </summary>
public class ReconnectingGatewayClientTests
{
  private sealed class FakeClient(int generation) : IAsyncDisposable
  {
    public int Generation { get; } = generation;
    public bool Disposed { get; private set; }

    public ValueTask DisposeAsync()
    {
      Disposed = true;
      return ValueTask.CompletedTask;
    }
  }

  private static HttpRequestException SessionNotFound()
    => new("Response status code does not indicate success: 404 (Not Found).", null, HttpStatusCode.NotFound);

  [Fact]
  public async Task SessaoPerdida_ReconectaERepeteUmaVez()
  {
    var generations = 0;
    var first = new FakeClient(++generations);
    var gateway = new ReconnectingGatewayClient<FakeClient>(_ => Task.FromResult(new FakeClient(++generations)), first);

    var result = await gateway.SendAsync(
      (client, _) => client.Generation == 1 ? throw SessionNotFound() : Task.FromResult($"gen{client.Generation}"),
      CancellationToken.None);

    Assert.Equal("gen2", result);
    Assert.True(first.Disposed);
  }

  [Fact]
  public async Task ErroQueNaoESessao_SobeSemRepetir()
  {
    var calls = 0;
    var gateway = new ReconnectingGatewayClient<FakeClient>(_ => Task.FromResult(new FakeClient(2)), new FakeClient(1));

    await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.SendAsync<string>(
      (_, _) =>
      {
        calls++;
        throw new InvalidOperationException("tool recusou o argumento");
      },
      CancellationToken.None));

    Assert.Equal(1, calls);
  }

  [Fact]
  public async Task SemClienteInicial_ConectaNaPrimeiraChamada()
  {
    var gateway = new ReconnectingGatewayClient<FakeClient>(_ => Task.FromResult(new FakeClient(7)));

    var generation = await gateway.SendAsync((client, _) => Task.FromResult(client.Generation), CancellationToken.None);

    Assert.Equal(7, generation);
  }

  [Theory]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.Forbidden)]
  [InlineData(HttpStatusCode.ServiceUnavailable)]
  public async Task FalhaHttp_NaoRepeteToolNemCriaOutraSessao(HttpStatusCode status)
  {
    var calls = 0;
    var connects = 0;
    await using var gateway = new ReconnectingGatewayClient<FakeClient>(
      _ => { connects++; return Task.FromResult(new FakeClient(2)); }, new FakeClient(1));

    await Assert.ThrowsAsync<HttpRequestException>(() => gateway.SendAsync<string>((_, _) =>
    {
      calls++;
      throw new HttpRequestException("HTTP", null, status);
    }, CancellationToken.None));

    Assert.Equal(1, calls);
    Assert.Equal(0, connects);
  }

  [Fact]
  public async Task ApiForaDoAr_DescartaOClienteSemRepetirEReconectaNaProximaChamada()
  {
    var calls = 0;
    var first = new FakeClient(1);
    await using var gateway = new ReconnectingGatewayClient<FakeClient>(_ => Task.FromResult(new FakeClient(2)), first);

    await Assert.ThrowsAsync<HttpRequestException>(() => gateway.SendAsync<int>((_, _) =>
    {
      calls++;
      throw new HttpRequestException("conexao recusada", new System.Net.Sockets.SocketException(10061));
    }, CancellationToken.None));
    var generation = await gateway.SendAsync((client, _) => Task.FromResult(client.Generation), CancellationToken.None);

    Assert.Equal(1, calls);
    Assert.True(first.Disposed);
    Assert.Equal(2, generation);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void IsSessionLost_ReconheceO404EmbrulhadoEIgnoraOResto(bool wrapped)
  {
    Exception notFound = SessionNotFound();
    var exception = wrapped ? new InvalidOperationException("falha no transporte", notFound) : notFound;

    Assert.True(ReconnectingGatewayClient<FakeClient>.IsSessionLost(exception));
    Assert.False(ReconnectingGatewayClient<FakeClient>.IsSessionLost(
      new HttpRequestException("erro interno", null, HttpStatusCode.InternalServerError)));
  }
}
