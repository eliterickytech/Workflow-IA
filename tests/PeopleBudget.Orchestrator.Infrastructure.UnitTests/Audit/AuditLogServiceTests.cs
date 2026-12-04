using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using System.Net;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.Audit;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Audit;

// AuditLogService: grava audit log capturando IP/User-Agent do HttpContext (opcional).
// Falhas ao gravar NAO devem propagar. Deps mockadas (NSubstitute).
public class AuditLogServiceTests
{
  private readonly IAuditLogRepository _repository = Substitute.For<IAuditLogRepository>();

  private AuditLogService Sut(IHttpContextAccessor? accessor = null)
    => new(_repository, accessor, Substitute.For<ILogger<AuditLogService>>());

  [Fact]
  public async Task RecordAsync_WithoutAccessor_PersistsLogWithNullClientContext()
  {
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut().RecordAsync("login_success", "user-1", "USER@x.com");

    await _repository.Received(1).AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());
    Assert.NotNull(captured);
    Assert.Equal("login_success", captured!.Action);
    Assert.Equal("user-1", captured.ActorUserId);
    Assert.Equal("user@x.com", captured.ActorEmail); // normalizado para lower
    Assert.Null(captured.IpAddress);
    Assert.Null(captured.UserAgent);
  }

  /// <summary>O cliente que ja recebeu a resposta fecha a conexao e cancela o RequestAborted.
  /// Com esse token, o insert era cancelado no meio e o registro se perdia: a gravacao precisa
  /// seguir com prazo proprio, nao com o token de quem chama.</summary>
  [Fact]
  public async Task RecordAsync_TokenDoChamadorCancelado_AindaGravaComTokenProprio()
  {
    CancellationToken used = default;
    _ = _repository.AddAsync(Arg.Any<AuditLog>(), Arg.Do<CancellationToken>(t => used = t));
    using var aborted = new CancellationTokenSource();
    await aborted.CancelAsync();

    await Sut().RecordAsync("http post /api/executions/{id}/hook-events", "user-1", "user@x.com", ct: aborted.Token);

    await _repository.Received(1).AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>());
    Assert.False(used.IsCancellationRequested);
    Assert.True(used.CanBeCanceled);
  }

  [Fact]
  public async Task RecordAsync_WithAccessorButNullContext_PersistsWithNullClientContext()
  {
    var accessor = Substitute.For<IHttpContextAccessor>();
    accessor.HttpContext.Returns((HttpContext?)null);
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut(accessor).RecordAsync("user_created", "actor", "a@x.com");

    Assert.NotNull(captured);
    Assert.Null(captured!.IpAddress);
    Assert.Null(captured.UserAgent);
  }

  [Fact]
  public async Task RecordAsync_UsesRemoteIpAndUserAgentFromContext()
  {
    var accessor = Accessor("203.0.113.7", new FakeHeaderDictionary(("User-Agent", "TestAgent/1.0")));
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut(accessor).RecordAsync("user_updated", "actor", "a@x.com");

    Assert.NotNull(captured);
    Assert.Equal("203.0.113.7", captured!.IpAddress);
    Assert.Equal("TestAgent/1.0", captured.UserAgent);
  }

  [Fact]
  public async Task RecordAsync_PrefersXForwardedForFirstHop()
  {
    var accessor = Accessor("10.0.0.1", new FakeHeaderDictionary(("X-Forwarded-For", "1.2.3.4, 5.6.7.8")));
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut(accessor).RecordAsync("login_failed", "actor", "a@x.com");

    Assert.Equal("1.2.3.4", captured!.IpAddress);
  }

  [Fact]
  public async Task RecordAsync_TruncatesLongUserAgent()
  {
    var longUa = new string('u', 700);
    var accessor = Accessor("10.0.0.1", new FakeHeaderDictionary(("User-Agent", longUa)));
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut(accessor).RecordAsync("login_failed", "actor", "a@x.com");

    Assert.Equal(500, captured!.UserAgent!.Length);
  }

  [Fact]
  public async Task RecordAsync_WithoutHttpContext_DerivesNullChannelAndCategory()
  {
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut().RecordAsync("user_updated", "actor", "a@x.com");

    Assert.NotNull(captured);
    Assert.Null(captured!.Channel);
    Assert.Equal(AuditCategory.Crud, captured.Category);
    Assert.Equal(AuditResult.Success, captured.Result);
  }

  [Fact]
  public async Task RecordAsync_WithHttpContext_SetsHttpChannel()
  {
    var accessor = Accessor("10.0.0.1", new FakeHeaderDictionary(("User-Agent", "UA/1")));
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut(accessor).RecordAsync("login_failed", "actor", "a@x.com");

    Assert.NotNull(captured);
    Assert.Equal(AuditChannel.Http, captured!.Channel);
    Assert.Equal(AuditCategory.Auth, captured.Category);
    Assert.Equal(AuditResult.Failure, captured.Result);
  }

  [Fact]
  public async Task RecordCliAsync_SetsCliChannelPromptAndOutput()
  {
    AuditLog? captured = null;
    _ = _repository.AddAsync(Arg.Do<AuditLog>(a => captured = a), Arg.Any<CancellationToken>());

    await Sut().RecordCliAsync(
      AuditAction.CliExecution, "system", "system@orchestrator",
      "run tests", "all green", null, AuditResult.Success);

    Assert.NotNull(captured);
    Assert.Equal(AuditChannel.Cli, captured!.Channel);
    Assert.Equal("run tests", captured.Prompt);
    Assert.Equal("all green", captured.Output);
    Assert.Equal(AuditResult.Success, captured.Result);
  }

  [Fact]
  public async Task RecordAsync_WhenRepositoryThrows_SwallowsException()
  {
    _ = _repository.AddAsync(Arg.Any<AuditLog>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException(new InvalidOperationException("boom")));

    // Nao deve propagar excecao.
    await Sut().RecordAsync("user_deleted", "actor", "a@x.com");
  }

  private static IHttpContextAccessor Accessor(string? ip, FakeHeaderDictionary headers)
  {
    var request = Substitute.For<HttpRequest>();
    request.Headers.Returns(headers);
    var connection = Substitute.For<ConnectionInfo>();
    if (ip is not null)
      connection.RemoteIpAddress.Returns(IPAddress.Parse(ip));
    var ctx = Substitute.For<HttpContext>();
    ctx.Connection.Returns(connection);
    ctx.Request.Returns(request);
    var accessor = Substitute.For<IHttpContextAccessor>();
    accessor.HttpContext.Returns(ctx);
    return accessor;
  }

  // IHeaderDictionary minima (o pacote nao-abstractions com HeaderDictionary concreta
  // nao esta referenciado); delega para um dicionario interno.
  private sealed class FakeHeaderDictionary : IHeaderDictionary
  {
    private readonly Dictionary<string, StringValues> _inner = new(StringComparer.OrdinalIgnoreCase);

    public FakeHeaderDictionary(params (string Key, string Value)[] items)
    {
      foreach (var (key, value) in items)
        _inner[key] = new StringValues(value);
    }

    public StringValues this[string key]
    {
      get => _inner.TryGetValue(key, out var v) ? v : StringValues.Empty;
      set => _inner[key] = value;
    }

    public long? ContentLength { get; set; }
    public ICollection<string> Keys => _inner.Keys;
    public ICollection<StringValues> Values => _inner.Values;
    public int Count => _inner.Count;
    public bool IsReadOnly => false;
    public void Add(string key, StringValues value) => _inner.Add(key, value);
    public void Add(KeyValuePair<string, StringValues> item) => _inner.Add(item.Key, item.Value);
    public void Clear() => _inner.Clear();
    public bool Contains(KeyValuePair<string, StringValues> item) => _inner.ContainsKey(item.Key);
    public bool ContainsKey(string key) => _inner.ContainsKey(key);
    public void CopyTo(KeyValuePair<string, StringValues>[] array, int arrayIndex) { }
    public IEnumerator<KeyValuePair<string, StringValues>> GetEnumerator() => _inner.GetEnumerator();
    public bool Remove(string key) => _inner.Remove(key);
    public bool Remove(KeyValuePair<string, StringValues> item) => _inner.Remove(item.Key);
    public bool TryGetValue(string key, out StringValues value) => _inner.TryGetValue(key, out value);
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _inner.GetEnumerator();
  }
}
