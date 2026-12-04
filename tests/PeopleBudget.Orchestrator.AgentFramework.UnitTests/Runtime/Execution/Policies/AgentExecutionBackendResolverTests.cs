using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Policies;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Policies;

public class AgentExecutionBackendResolverTests
{
  [Fact]
  public async Task BackendRegistersPendingReviewBeforeExecutingAndRestoresActor()
  {
    var executionId = Guid.NewGuid();
    var request = ExecutionTestFactory.CreateRequest(agent: ExecutionTestFactory.CreateAgent("ExpertDeveloper"), executionId: executionId);
    var reviews = Substitute.For<IMongoReviewService>();
    var events = new List<string>();
    reviews.RequireAsync(executionId, request.Projects, Arg.Any<CancellationToken>()).Returns(_ =>
    {
      Assert.Equal(executionId, MongoReviewActorContext.Current?.ExecutionId);
      events.Add("pending");
      return Task.CompletedTask;
    });
    var backend = Substitute.For<IAgentExecutionBackend>();
    backend.CanHandle(Arg.Any<string>()).Returns(true);
    backend.ExecuteAsync(request, Arg.Any<CancellationToken>()).Returns(_ =>
    {
      Assert.Equal("ExpertDeveloper", MongoReviewActorContext.Current?.AgentName);
      events.Add("execute");
      return Task.FromResult(new AgentExecutionResult("test", true, "ok"));
    });
    var resolver = new AgentExecutionBackendResolver([backend], Substitute.For<IAgentExecutionBackendNameResolver>(), reviews);
    var prior = MongoReviewActorContext.Current;
    await resolver.ExecuteAsync(request);
    Assert.Equal(new[] { "pending", "execute" }, events);
    Assert.Same(prior, MongoReviewActorContext.Current);
  }

  [Fact]
  public async Task OtherAgentsDoNotRegisterBackendDeliveries()
  {
    var request = ExecutionTestFactory.CreateRequest(executionId: Guid.NewGuid());
    var reviews = Substitute.For<IMongoReviewService>();
    var backend = Substitute.For<IAgentExecutionBackend>();
    backend.CanHandle(Arg.Any<string>()).Returns(true);
    backend.ExecuteAsync(request, Arg.Any<CancellationToken>()).Returns(new AgentExecutionResult("test", true, "ok"));
    await new AgentExecutionBackendResolver([backend], Substitute.For<IAgentExecutionBackendNameResolver>(), reviews).ExecuteAsync(request);
    await reviews.DidNotReceiveWithAnyArgs().RequireAsync(default, default!, default);
  }

  [Fact]
  public async Task ExecuteAsync_PicksBackendThatCanHandleResolvedName()
  {
    var request = ExecutionTestFactory.CreateRequest();
    var expected = new AgentExecutionResult("claude-cli", true, "ok");

    var matching = Substitute.For<IAgentExecutionBackend>();
    matching.CanHandle("claude-cli").Returns(true);
    matching.ExecuteAsync(request, Arg.Any<CancellationToken>()).Returns(Task.FromResult(expected));

    var other = Substitute.For<IAgentExecutionBackend>();
    other.CanHandle(Arg.Any<string>()).Returns(false);

    var nameResolver = Substitute.For<IAgentExecutionBackendNameResolver>();
    nameResolver.Resolve(request).Returns("claude-cli");

    var resolver = new AgentExecutionBackendResolver(new[] { other, matching }, nameResolver);

    var result = await resolver.ExecuteAsync(request);

    Assert.Same(expected, result);
    await matching.Received(1).ExecuteAsync(request, Arg.Any<CancellationToken>());
    await other.DidNotReceive().ExecuteAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_WhenNoBackendCanHandle_FallsBackToFirst()
  {
    var request = ExecutionTestFactory.CreateRequest();
    var expected = new AgentExecutionResult("first", true, "fallback");

    var first = Substitute.For<IAgentExecutionBackend>();
    first.CanHandle(Arg.Any<string>()).Returns(false);
    first.ExecuteAsync(request, Arg.Any<CancellationToken>()).Returns(Task.FromResult(expected));

    var second = Substitute.For<IAgentExecutionBackend>();
    second.CanHandle(Arg.Any<string>()).Returns(false);

    var nameResolver = Substitute.For<IAgentExecutionBackendNameResolver>();
    nameResolver.Resolve(request).Returns("unknown");

    var resolver = new AgentExecutionBackendResolver(new[] { first, second }, nameResolver);

    var result = await resolver.ExecuteAsync(request);

    Assert.Same(expected, result);
    await first.Received(1).ExecuteAsync(request, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_WhenNoBackendsRegistered_Throws()
  {
    var request = ExecutionTestFactory.CreateRequest();
    var nameResolver = Substitute.For<IAgentExecutionBackendNameResolver>();
    nameResolver.Resolve(request).Returns("claude-cli");

    var resolver = new AgentExecutionBackendResolver(
      Array.Empty<IAgentExecutionBackend>(), nameResolver);

    await Assert.ThrowsAsync<InvalidOperationException>(() => resolver.ExecuteAsync(request));
  }

  [Fact]
  public async Task ExecuteAsync_PropagatesCancellationTokenToBackend()
  {
    var request = ExecutionTestFactory.CreateRequest();
    using var cts = new CancellationTokenSource();
    var expected = new AgentExecutionResult("claude-cli", true, "ok");

    var backend = Substitute.For<IAgentExecutionBackend>();
    backend.CanHandle("claude-cli").Returns(true);
    backend.ExecuteAsync(request, cts.Token).Returns(Task.FromResult(expected));

    var nameResolver = Substitute.For<IAgentExecutionBackendNameResolver>();
    nameResolver.Resolve(request).Returns("claude-cli");

    var resolver = new AgentExecutionBackendResolver(new[] { backend }, nameResolver);

    var result = await resolver.ExecuteAsync(request, cts.Token);

    Assert.Same(expected, result);
    await backend.Received(1).ExecuteAsync(request, cts.Token);
  }
}
