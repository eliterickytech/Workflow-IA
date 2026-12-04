using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.MongoReview;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

[Collection("mongo")]
public class MongoSpecialistJobsTests
{
  private readonly MongoSpecialistJobs _jobs;
  private readonly IMongoReviewService _reviews = Substitute.For<IMongoReviewService>();
  private readonly WorkflowExecution _execution = WorkflowExecution.Enqueue(WorkflowId.CreateNew(), "S", "DRH-1", "", [], ownerUserId: Guid.NewGuid().ToString(), projectId: Guid.NewGuid());
  public MongoSpecialistJobsTests(MongoFixture fixture)
  {
    fixture.Reset<BsonDocument>("mongo_specialist_jobs");
    var executions = Substitute.For<IWorkflowExecutionRepository>();
    executions.GetByIdAsync(_execution.Id, Arg.Any<CancellationToken>()).Returns(_execution);
    _jobs = new(fixture.Database, _reviews, executions);
  }

  [Fact]
  public async Task RequestIsImmediateIdempotentWhileActiveAndClaimIsExclusive()
  {
    var first = await _jobs.RequestAsync(_execution.Id, "Conferir consultas", default);
    var repeated = await _jobs.RequestAsync(_execution.Id, "Conferir consultas", default);
    Assert.Equal(first.RequestId, repeated.RequestId);
    Assert.Equal("queued", repeated.Status);
    var claimed = await _jobs.ClaimAsync(default);
    Assert.NotNull(claimed);
    Assert.Equal(_execution.OwnerUserId, claimed.OwnerUserId);
    Assert.Null(await _jobs.ClaimAsync(default));
    await _jobs.PhaseAsync(_execution.Id, "testando-conexao-dev", default);
    await _jobs.FinishAsync(claimed, null, "DEV indisponivel", default);
    var status = await _jobs.StatusAsync(_execution.Id, default);
    Assert.Equal("failed", status!.Status);
    Assert.Equal("testando-conexao-dev", status.Phase);
    Assert.Equal("DEV indisponivel", status.Error);
    Assert.NotNull(status.FinishedAt);
  }

  [Fact]
  public async Task OldCompletionCannotOverwriteNewRequest()
  {
    await _jobs.RequestAsync(_execution.Id, "Revisar", default);
    var first = (await _jobs.ClaimAsync(default))!;
    await _jobs.FinishAsync(first, "Parecer produzido", null, default);
    var second = await _jobs.RequestAsync(_execution.Id, "Revisar nova alteracao", default);
    Assert.NotEqual(first.RequestId, second.RequestId);
    await _jobs.FinishAsync(first, null, "Erro atrasado", default);
    Assert.Equal(second.RequestId, (await _jobs.StatusAsync(_execution.Id, default))!.RequestId);
    Assert.Equal("queued", (await _jobs.StatusAsync(_execution.Id, default))!.Status);
  }

  [Fact]
  public async Task AuthorizationFailureDoesNotQueueWork()
  {
    _reviews.RequireAsync(_execution.Id, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
      .Returns(Task.FromException(new UnauthorizedAccessException()));
    await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _jobs.RequestAsync(_execution.Id, "Revisar", default));
    Assert.Null(await _jobs.ClaimAsync(default));
  }
}
