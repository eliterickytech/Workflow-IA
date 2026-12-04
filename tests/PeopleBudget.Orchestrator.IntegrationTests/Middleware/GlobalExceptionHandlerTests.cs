using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.API.Middleware;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.IntegrationTests.Middleware;

public class GlobalExceptionHandlerTests
{
  private sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
  {
    public List<LogLevel> Levels { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
      => Levels.Add(logLevel);
  }

  private static DefaultHttpContext Context()
  {
    var context = new DefaultHttpContext();
    context.Request.Path = "/health";
    context.Response.Body = new MemoryStream();
    context.RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider();
    return context;
  }

  [Fact]
  public async Task ClientCancellationBeforeHeadersReturns499WithoutWritingAnErrorBody()
  {
    var context = Context();
    context.RequestAborted = new CancellationToken(canceled: true);
    var logger = new RecordingLogger();
    await new GlobalExceptionHandler(_ => throw new OperationCanceledException(context.RequestAborted), logger).InvokeAsync(context);
    Assert.Equal(499, context.Response.StatusCode);
    Assert.Equal(0, context.Response.Body.Length);
    Assert.DoesNotContain(LogLevel.Error, logger.Levels);
  }

  [Theory]
  [InlineData("cancelled")]
  [InlineData("domain")]
  [InlineData("validation")]
  [InlineData("unexpected")]
  public async Task StartedStreamingResponseIsAbortedWithoutChangingStatusOrAppendingJson(string failure)
  {
    var context = Context();
    context.Request.Path = "/mcp";
    var response = Substitute.For<IHttpResponseFeature>();
    response.HasStarted.Returns(true);
    response.StatusCode.Returns(200);
    var lifetime = Substitute.For<IHttpRequestLifetimeFeature>();
    lifetime.RequestAborted.Returns(failure == "cancelled" ? new CancellationToken(canceled: true) : CancellationToken.None);
    context.Features.Set(response);
    context.Features.Set(lifetime);
    Exception error = failure switch
    {
      "cancelled" => new OperationCanceledException(lifetime.RequestAborted),
      "domain" => new DomainException("Falha do dominio"),
      "validation" => new ValidationException("Falha de validacao"),
      _ => new InvalidOperationException("Falha do streaming")
    };
    var logger = new RecordingLogger();
    await new GlobalExceptionHandler(_ => throw error, logger).InvokeAsync(context);
    response.DidNotReceive().StatusCode = Arg.Any<int>();
    lifetime.Received(1).Abort();
    Assert.Equal(0, context.Response.Body.Length);
    Assert.Equal(failure == "cancelled" ? 0 : 1, logger.Levels.Count(l => l == LogLevel.Error));
  }

  [Fact]
  public async Task ServerCancellationRemainsVisibleAs503RatherThanClientDisconnection()
  {
    var context = Context();
    var logger = new RecordingLogger();
    await new GlobalExceptionHandler(_ => throw new OperationCanceledException(), logger).InvokeAsync(context);
    Assert.Equal(503, context.Response.StatusCode);
    context.Response.Body.Position = 0;
    using var json = await JsonDocument.ParseAsync(context.Response.Body);
    Assert.Equal("OperationCancelled", json.RootElement.GetProperty("type").GetString());
    Assert.Contains(LogLevel.Warning, logger.Levels);
  }

  [Theory]
  [InlineData(false, 500, "InternalError")]
  [InlineData(true, 422, "DomainError")]
  public async Task OrdinaryFailuresKeepTheExistingJsonContract(bool domain, int expectedStatus, string type)
  {
    var context = Context();
    Exception error = domain ? new DomainException("Mensagem publica") : new InvalidOperationException("Detalhe privado");
    await new GlobalExceptionHandler(_ => throw error, new RecordingLogger()).InvokeAsync(context);
    Assert.Equal(expectedStatus, context.Response.StatusCode);
    context.Response.Body.Position = 0;
    using var json = await JsonDocument.ParseAsync(context.Response.Body);
    Assert.Equal(type, json.RootElement.GetProperty("type").GetString());
    Assert.DoesNotContain("Detalhe privado", json.RootElement.ToString());
  }
}
