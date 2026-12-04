using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Infrastructure.Webhooks;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Webhooks;

// Cobre NotifyAsync: url em branco (curto-circuito), sucesso 2xx, resposta de
// erro, excecao de transporte (capturada -> false) e OperationCanceledException
// (propagada). HttpClient e alimentado por um HttpMessageHandler falso.
public class WebhookNotifierTests
{
  private sealed class StubHandler : HttpMessageHandler
  {
    private readonly HttpStatusCode _status;
    private readonly Exception? _throw;

    public int Calls;
    public Uri? LastUri;
    public HttpMethod? LastMethod;
    public string? LastBody;

    public StubHandler(HttpStatusCode status) => _status = status;
    public StubHandler(Exception toThrow) { _throw = toThrow; _status = HttpStatusCode.OK; }

    protected override async Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request, CancellationToken cancellationToken)
    {
      Calls++;
      LastMethod = request.Method;
      LastUri = request.RequestUri;
      if (request.Content != null)
        LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
      if (_throw != null) throw _throw;
      return new HttpResponseMessage(_status) { Content = new StringContent("ok") };
    }
  }

  private static (WebhookNotifier Sut, HttpClient Client) Build(
    StubHandler handler, WebhookDeliverySettings? settings = null)
  {
    var client = new HttpClient(handler);
    var sut = new WebhookNotifier(
      client,
      Options.Create(settings ?? new WebhookDeliverySettings()),
      Substitute.For<ILogger<WebhookNotifier>>());
    return (sut, client);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task Notify_WithBlankUrl_ReturnsFalseWithoutHttpCall(string? url)
  {
    var handler = new StubHandler(HttpStatusCode.OK);
    var (sut, _) = Build(handler);

    var result = await sut.NotifyAsync(url!, new { a = 1 });

    Assert.False(result);
    Assert.Equal(0, handler.Calls);
  }

  [Fact]
  public async Task Notify_WhenSuccess_ReturnsTrueAndPostsPayload()
  {
    var handler = new StubHandler(HttpStatusCode.OK);
    var (sut, _) = Build(handler);

    var result = await sut.NotifyAsync("https://hook.example/notify", new { evt = "started", n = 7 });

    Assert.True(result);
    Assert.Equal(1, handler.Calls);
    Assert.Equal(HttpMethod.Post, handler.LastMethod);
    Assert.Equal("https://hook.example/notify", handler.LastUri!.ToString());
    Assert.Contains("evt", handler.LastBody);
    Assert.Contains("started", handler.LastBody);
  }

  [Fact]
  public async Task Notify_WhenNonSuccessStatus_ReturnsFalse()
  {
    var handler = new StubHandler(HttpStatusCode.InternalServerError);
    var (sut, _) = Build(handler);

    Assert.False(await sut.NotifyAsync("https://hook.example/notify", new { a = 1 }));
  }

  [Fact]
  public async Task Notify_WhenTransportThrows_ReturnsFalse()
  {
    var handler = new StubHandler(new HttpRequestException("conexao recusada"));
    var (sut, _) = Build(handler);

    Assert.False(await sut.NotifyAsync("https://hook.example/notify", new { a = 1 }));
  }

  [Fact]
  public async Task Notify_WhenCanceled_PropagatesOperationCanceled()
  {
    var handler = new StubHandler(new OperationCanceledException());
    var (sut, _) = Build(handler);

    // HttpClient pode reembrulhar a OCE do handler em TaskCanceledException
    // (subclasse), entao aceitamos qualquer OperationCanceledException.
    await Assert.ThrowsAnyAsync<OperationCanceledException>(
      () => sut.NotifyAsync("https://hook.example/notify", new { a = 1 }));
  }

  [Theory]
  [InlineData(0, 1)]   // Math.Max(1, 0) -> 1s
  [InlineData(45, 45)]
  public async Task Notify_AppliesTimeoutFromSettings(int configured, int expectedSeconds)
  {
    var handler = new StubHandler(HttpStatusCode.OK);
    var (sut, client) = Build(handler, new WebhookDeliverySettings { TimeoutSeconds = configured });

    await sut.NotifyAsync("https://hook.example/notify", new { a = 1 });

    Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), client.Timeout);
  }
}
