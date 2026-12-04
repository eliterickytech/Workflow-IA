using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.Scoping;
using PeopleBudget.Orchestrator.Domain.Aggregates.Project;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.MongoReview;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.MongoReview;

public class MongoReviewServiceTests
{
  [Fact]
  public async Task PreparedDiffWithoutDataAccessDoesNotRequireSpecialistOrHistoricalApproval()
  {
    _revision.ScopeAsync(_execution.Id, "hr-management", Arg.Any<CancellationToken>())
      .Returns(new MongoReviewScope(false, []));
    var result = await Service.CheckAsync(_execution.Id, "Management", "", default);
    Assert.True(result.Allowed);
    Assert.Null(result.ReviewId);
    await _revision.DidNotReceive().ReadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    await _store.DidNotReceive().ForExecutionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task NoDataAccessInOneCheckoutCannotWaiveReviewOfADifferentIndex()
  {
    _revision.ScopeAsync(_execution.Id, "hr-management", Arg.Any<CancellationToken>())
      .Returns(new MongoReviewScope(false, []));
    var result = await Service.CheckAsync(_execution.Id, "Management", "index-from-another-checkout", default);
    Assert.False(result.Allowed);
    Assert.Contains("diverge", result.Reason);
  }

  [Fact]
  public async Task DataAccessDiffStillRequiresTheSpecialist()
  {
    _revision.ScopeAsync(_execution.Id, "hr-management", Arg.Any<CancellationToken>())
      .Returns(new MongoReviewScope(true, ["Infra/Repositories/EmployeeRepository.cs"]));
    var result = await Service.CheckAsync(_execution.Id, "Management", "current", default);
    Assert.False(result.Allowed);
  }
  private readonly Guid _project = Guid.NewGuid();
  private readonly Guid _owner = Guid.NewGuid();
  private readonly Dictionary<Guid, MongoReviewRecord> _records = [];
  private readonly Dictionary<Guid, MongoReadCapture> _captures = [];
  private readonly Dictionary<Guid, MongoSpecialistInvocation> _runs = [];
  private readonly IMongoReviewStore _store = Substitute.For<IMongoReviewStore>();
  private readonly IWorkflowExecutionRepository _executions = Substitute.For<IWorkflowExecutionRepository>();
  private readonly IActivityRepository _activities = Substitute.For<IActivityRepository>();
  private readonly ISubProjectRepository _subProjects = Substitute.For<ISubProjectRepository>();
  private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
  private readonly IMongoReviewRevision _revision = Substitute.For<IMongoReviewRevision>();
  private readonly IProductDatabaseEnvironments _environments = Substitute.For<IProductDatabaseEnvironments>();
  private readonly WorkflowExecution _execution;
  private MongoReviewService Service => new(_store, _executions, _activities, _subProjects, _user, _revision, _environments);

  public MongoReviewServiceTests()
  {
    _execution = WorkflowExecution.RegisterTracking(WorkflowId.CreateNew(), Guid.NewGuid(), "RIC-282 - Mongo", "Harness",
      ownerUserId: _owner.ToString(), projectId: _project);
    _executions.GetByIdAsync(_execution.Id, Arg.Any<CancellationToken>()).Returns(_execution);
    _user.IsAuthenticated.Returns(true);
    _user.UserId.Returns(_owner);
    _user.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.Of([_project]));
    _user.GetSquadScopeAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
    _user.GetSquadViewScopeAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyCollection<Guid>?>(null));
    var sub = SubProject.Create("Management", "Management API", "", null, "../hr-peoplebudget/hr-management", _owner);
    sub.AttachProject(new ProjectId(_project));
    _subProjects.GetAllAsync(Arg.Any<CancellationToken>()).Returns(new[] { sub });
    _revision.ReadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("index-v1");
    _store.InsertAsync(Arg.Any<MongoReviewRecord>(), Arg.Any<CancellationToken>()).Returns(c => { var r = c.Arg<MongoReviewRecord>(); _records.Add(r.Id, r); return Task.CompletedTask; });
    _store.ReplaceAsync(Arg.Any<MongoReviewRecord>(), Arg.Any<CancellationToken>()).Returns(c => { var r = c.Arg<MongoReviewRecord>(); _records[r.Id] = r; return Task.CompletedTask; });
    _store.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Task.FromResult(_records.GetValueOrDefault(c.Arg<Guid>())));
    _store.ForExecutionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Task.FromResult<IReadOnlyList<MongoReviewRecord>>(_records.Values.Where(r => r.ExecutionId == c.Arg<Guid>()).OrderByDescending(r => r.CreatedAt).ToList()));
    _store.ForActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Task.FromResult<IReadOnlyList<MongoReviewRecord>>(_records.Values.Where(r => r.ProjectId == c.ArgAt<Guid>(0) && r.ActivityId == c.ArgAt<Guid>(1)).OrderByDescending(r => r.CreatedAt).ToList()));
    _store.SaveInvocationAsync(Arg.Any<MongoSpecialistInvocation>(), Arg.Any<CancellationToken>()).Returns(c => { var r = c.Arg<MongoSpecialistInvocation>(); _runs[r.Id] = r; return Task.CompletedTask; });
    _store.GetInvocationAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Task.FromResult(_runs.GetValueOrDefault(c.Arg<Guid>())));
    _store.GetCaptureAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => Task.FromResult(_captures.GetValueOrDefault(c.Arg<Guid>())));
    _store.InsertCaptureAsync(Arg.Any<MongoReadCapture>(), Arg.Any<CancellationToken>()).Returns(c => { var r = c.Arg<MongoReadCapture>(); _captures.Add(r.Id, r); return Task.CompletedTask; });
  }

  private Task<MongoReviewRecord> Begin(Guid? run = null) => Service.BeginAsync(_execution.Id, "Management", default, run);
  private Task<MongoReviewRecord> NoImpact(Guid id) => Service.SubmitAsync(id, new("no-impact", "Somente validacao de entrada, sem consulta MongoDB.", "Nenhuma alteracao recomendada.", []), default);
  private Task<MongoReviewGate> Gate() => Service.CheckAsync(_execution.Id, "hr-management", "index-v1", default);

  [Fact]
  public async Task HookCanResolveALocalRepositoryAliasByItsCompleteGitFingerprint()
  {
    var run = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    await NoImpact((await Begin(run)).Id);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, run, true, default);
    Assert.True((await Service.CheckAsync(_execution.Id, "remote-name-different-from-local-directory", "index-v1", default)).Allowed);
    Assert.True((await Service.CheckAsync(_execution.Id, "Management", string.Empty, default)).Allowed);
    await Begin();
    Assert.False((await Service.CheckAsync(_execution.Id, "remote-name-different-from-local-directory", "index-v1", default)).Allowed);
  }

  [Fact]
  public async Task DashboardUsesTheLatestReviewAndCountsNoImpactWithoutMeasuredGain()
  {
    var now = DateTime.UtcNow;
    var old = new MongoReviewRecord(Guid.NewGuid(), _project, _execution.ActivityId!.Value, _execution.Id,
      "RIC-282", "hr-management", _owner.ToString(), now.AddMinutes(-1), "pending");
    var current = old with { Id = Guid.NewGuid(), CreatedAt = now, Status = "no-impact", SpecialistInvoked = true, Queries = [] };
    _store.ListAsync(Arg.Any<ProjectScope>(), null, _owner.ToString(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), 2001, Arg.Any<CancellationToken>())
      .Returns(new[] { current, old });
    var dashboard = await Service.DashboardAsync(now.AddDays(-1), now.AddMinutes(1), default);
    Assert.Equal(1, dashboard.Total);
    Assert.Equal(1, dashboard.Analyzed);
    Assert.Equal(0, dashboard.Measured);
    Assert.Equal(current.Id, Assert.Single(dashboard.Items).Id);
    await _store.Received(1).ListAsync(Arg.Is<ProjectScope>(s => s.Allows(_project)), null, _owner.ToString(),
      Arg.Any<DateTime>(), Arg.Any<DateTime>(), 2001, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CallerSuppliedPercentageIsIgnoredWithoutMeasurementReceipts()
  {
    var review = await Begin();
    var result = await Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "recommendation", "recommended", Comparison: new(true, "invented", 100, 1, 99))]), default);
    Assert.Null(Assert.Single(result.Queries!).Comparison);
  }

  [Theory]
  [InlineData("recommended", null)]
  [InlineData("applied", 75d)]
  public async Task PercentageRequiresBothComparableReceiptsAndAnAppliedChange(string changeStatus, double? expected)
  {
    var review = await Begin();
    var before = new MongoReadCapture(Guid.NewGuid(), review.Id, "q", "dev", "tenant-test", "Employee", "s", "{}",
      DateTime.UtcNow.AddMinutes(-1), Enumerable.Repeat(100d, 9).ToArray(), 100, "digest", 20, 100, true);
    var after = before with { Id = Guid.NewGuid(), CapturedAt = DateTime.UtcNow, SamplesMs = Enumerable.Repeat(25d, 9).ToArray(), MedianMs = 25 };
    _captures.Add(before.Id, before);
    _captures.Add(after.Id, after);
    var result = await Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "recommendation", changeStatus, before.Id, after.Id, new(true, "invented", 100, 1, 99))]), default);
    Assert.Equal(expected, Assert.Single(result.Queries!).Comparison!.GainPercent);
  }

  [Theory]
  [InlineData("recommended")]
  [InlineData("applied")]
  public async Task SuggestionWithoutRecommendationIsRejected(string changeStatus)
  {
    var review = await Begin();
    await Assert.ThrowsAsync<DomainException>(() => Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", " ", changeStatus)]), default));
  }

  [Fact]
  public async Task ProblemAndRationaleArePersistedAndOptional()
  {
    var review = await Begin();
    var result = await Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "Criar indice { companyGroupId: 1 }", "recommended",
        Problem: " COLLSCAN em Employee: 120000 docs examinados para 300 retornados ", Rationale: "Le so as 300 chaves do grupo."),
       new("legacy", "Employee", "{}", "summary", "Projetar somente os campos usados", "recommended", Rationale: "  ")]), default);
    Assert.Equal("COLLSCAN em Employee: 120000 docs examinados para 300 retornados", result.Queries![0].Problem);
    Assert.Equal("Le so as 300 chaves do grupo.", result.Queries[0].Rationale);
    Assert.Null(result.Queries[1].Problem);
    Assert.Null(result.Queries[1].Rationale);
    Assert.Equal(result.Queries[0].Problem, _records[review.Id].Queries![0].Problem);
  }

  [Fact]
  public async Task AnonymousDashboardDoesNotQueryTheStore()
  {
    _user.IsAuthenticated.Returns(false);
    var dashboard = await Service.DashboardAsync(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow, default);
    Assert.Empty(dashboard.Items);
    await _store.DidNotReceiveWithAnyArgs().ListAsync(default!, default, default, default, default, default, default);
  }

  [Fact]
  public async Task NoImpactRequiresRealInvocationAndDoesNotInventGain()
  {
    var run = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    var review = await Begin(run);
    Assert.Equal("hr-management", review.Repository);
    await NoImpact(review.Id);
    Assert.False((await Gate()).Allowed);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, run, true, default);
    Assert.True((await Gate()).Allowed);
    Assert.Empty(_records[review.Id].Queries!);
  }

  [Fact]
  public async Task SelfDeclaredCompletionWithoutInvocationCannotUnlockCommit()
  {
    var review = await Begin();
    await NoImpact(review.Id);
    Assert.False((await Gate()).Allowed);
  }

  [Fact]
  public async Task FailureAttestsOnlyItsOwnRunAndCannotApproveAnotherReview()
  {
    var firstRun = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    var secondRun = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    var first = await Begin(firstRun);
    var second = await Begin(secondRun);
    await NoImpact(first.Id);
    await NoImpact(second.Id);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, firstRun, true, default);
    Assert.True(_records[first.Id].SpecialistInvoked);
    Assert.False(_records[second.Id].SpecialistInvoked);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, secondRun, false, default);
    Assert.Equal("blocked", _records[second.Id].Status);
    Assert.False((await Gate()).Allowed);
  }

  [Fact]
  public async Task IndexChangeAfterApprovalInvalidatesTheGate()
  {
    var run = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    await NoImpact((await Begin(run)).Id);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, run, true, default);
    _revision.ReadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("index-v2");
    Assert.False((await Gate()).Allowed);
  }

  [Fact]
  public async Task IndexChangeDuringReviewRejectsSubmission()
  {
    var review = await Begin();
    _revision.ReadAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("changed");
    await Assert.ThrowsAsync<DomainException>(() => NoImpact(review.Id));
  }

  [Theory]
  [InlineData("project")]
  [InlineData("owner")]
  [InlineData("squad")]
  [InlineData("anonymous")]
  public async Task UnauthorizedAccessDoesNotReadTheFilesystem(string scope)
  {
    if (scope == "project") _user.GetProjectScopeAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(ProjectScope.None);
    if (scope == "owner") _user.UserId.Returns(Guid.NewGuid());
    if (scope == "squad") _user.GetSquadScopeAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<Guid>());
    if (scope == "anonymous") _user.IsAuthenticated.Returns(false);
    await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Begin());
    await _revision.DidNotReceiveWithAnyArgs().ReadAsync(default, default!, default);
  }

  [Fact]
  public async Task ProductionBenchmarkIsRejectedBeforeOpeningAConnection()
  {
    var review = await Begin();
    await Assert.ThrowsAsync<DomainException>(() => Service.CaptureAsync(review.Id,
      new("q", "prod", "tenant-test", "Employee", "scenario"), default));
    await _environments.DidNotReceiveWithAnyArgs().OpenAsync(default, default!, default);
  }

  [Theory]
  [InlineData("{\"$where\":\"while(true){}\"}", null)]
  [InlineData(null, "[{\"$merge\":\"Employee\"},{\"$limit\":20}]")]
  [InlineData(null, "[{\"$match\":{}}]")]
  public async Task InvalidBenchmarkIsRejectedBeforeOpeningAConnection(string? filter, string? pipeline)
  {
    var review = await Begin();
    await Assert.ThrowsAsync<DomainException>(() => Service.CaptureAsync(review.Id,
      new("q", "dev", "tenant-test", "Employee", "scenario", FilterJson: filter, PipelineJson: pipeline), default));
    await _environments.DidNotReceiveWithAnyArgs().OpenAsync(default, default!, default);
  }

  [Fact]
  public async Task CaptureWarmsUpAndPersistsOnlySanitizedEvidence()
  {
    var review = await Begin();
    var reader = Substitute.For<IProductDatabaseReadService>();
    _environments.OpenAsync(_project, "dev", Arg.Any<CancellationToken>()).Returns(new ProductDatabaseSession("dev", reader, [new("Test", "test", "tenant-test", true)]));
    reader.GetStatsAsync("Employee", "tenant-test", Arg.Any<CancellationToken>()).Returns(new ProductDatabaseStatsResult("Employee", 100, 1000, 100, 1, new("tenant-test", "stats", "Employee")));
    reader.FindAsync("Employee", "tenant-test", Arg.Any<string?>(), null, null, 20, Arg.Any<CancellationToken>()).Returns(new ProductDatabaseFindResult("Employee", ["{\"name\":\"private-name\"}"], new("tenant-test", "find", "Employee")));
    reader.ExplainQueryAsync(Arg.Any<ProductExplainRequest>(), Arg.Any<CancellationToken>()).Returns(
      "{\"executionStats\":{\"nReturned\":1,\"totalDocsExamined\":1000,\"totalKeysExamined\":0,\"executionStages\":{\"stage\":\"LIMIT\",\"inputStage\":{\"stage\":\"COLLSCAN\"}}}}");
    var capture = await Service.CaptureAsync(review.Id, new("q", "dev", "test", "Employee", "active", FilterJson: "{\"name\":\"private-name\"}"), default);
    Assert.Equal(9, capture.SamplesMs.Count);
    Assert.True(capture.Stable);
    Assert.DoesNotContain("private-name", System.Text.Json.JsonSerializer.Serialize(capture));
    Assert.Equal(new MongoExplainWork(1000, 0, 1, "COLLSCAN", null), capture.Work);
    await reader.Received(1).ExplainQueryAsync(Arg.Is<ProductExplainRequest>(r => r.ExecutionStats && r.Database == "tenant-test"
      && r.Collection == "Employee" && r.Limit == 20), Arg.Any<CancellationToken>());
    await reader.Received(11).FindAsync("Employee", "tenant-test", Arg.Any<string?>(), null, null, 20, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CaptureAllowsTheConfiguredControlDatabaseForReadOnlyDevReview()
  {
    var review = await Begin();
    var reader = Substitute.For<IProductDatabaseReadService>();
    _environments.OpenAsync(_project, "dev", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseSession("dev", reader, [], "peoplebudget"));
    reader.GetStatsAsync("Employee", "peoplebudget", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseStatsResult("Employee", 100, 1000, 100, 1, new("peoplebudget", "stats", "Employee")));
    reader.FindAsync("Employee", "peoplebudget", null, null, null, 20, Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult("Employee", [], new("peoplebudget", "find", "Employee")));
    var capture = await Service.CaptureAsync(review.Id, new("q", "dev", "peoplebudget", "Employee", "base"), default);
    Assert.Equal("peoplebudget", capture.Tenant);
    await reader.Received(11).FindAsync("Employee", "peoplebudget", null, null, null, 20, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task CaptureFromAnotherExecutionIsRejected()
  {
    var review = await Begin();
    var foreign = review with { Id = Guid.NewGuid(), ExecutionId = Guid.NewGuid() };
    _records.Add(foreign.Id, foreign);
    var capture = new MongoReadCapture(Guid.NewGuid(), foreign.Id, "q", "dev", "tenant-test", "Employee", "s", "{}", DateTime.UtcNow, [100, 100, 100, 100, 100, 100, 100], 100, "digest", 20, 100, true);
    _captures.Add(capture.Id, capture);
    await Assert.ThrowsAsync<DomainException>(() => Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "recommendation", "recommended", capture.Id, capture.Id)]), default));
  }

  [Fact]
  public async Task CaptureSurvivesExplainFailureWithoutWork()
  {
    var review = await Begin();
    var reader = Substitute.For<IProductDatabaseReadService>();
    _environments.OpenAsync(_project, "dev", Arg.Any<CancellationToken>()).Returns(new ProductDatabaseSession("dev", reader, [new("Test", "test", "tenant-test", true)]));
    reader.GetStatsAsync("Employee", "tenant-test", Arg.Any<CancellationToken>()).Returns(new ProductDatabaseStatsResult("Employee", 100, 1000, 100, 1, new("tenant-test", "stats", "Employee")));
    reader.FindAsync("Employee", "tenant-test", Arg.Any<string?>(), null, null, 20, Arg.Any<CancellationToken>()).Returns(new ProductDatabaseFindResult("Employee", ["{}"], new("tenant-test", "find", "Employee")));
    reader.ExplainQueryAsync(Arg.Any<ProductExplainRequest>(), Arg.Any<CancellationToken>()).Returns<string>(_ => throw new InvalidOperationException("explain"));
    var capture = await Service.CaptureAsync(review.Id, new("q", "dev", "test", "Employee", "active"), default);
    Assert.Null(capture.Work);
    Assert.Equal(9, capture.SamplesMs.Count);
  }

  [Fact]
  public async Task BaselineUsesTheLatestReviewOfTheActivityAndItsCaptures()
  {
    Assert.Equal(MongoBaselineState.ReviewMissing, (await Service.BaselineAsync(_execution.Id, "Management", default)).State);

    var run = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    var review = await Begin(run);
    var before = new MongoReadCapture(Guid.NewGuid(), review.Id, "q", "dev", "tenant-test", "Employee", "ativos", "{}",
      DateTime.UtcNow.AddMinutes(-2), Enumerable.Repeat(100d, 9).ToArray(), 100, "digest", 20, 100, true,
      Work: new MongoExplainWork(100, 0, 20, "COLLSCAN", null));
    _captures.Add(before.Id, before);
    await Service.SubmitAsync(review.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "recommendation", "applied", before.Id)]), default);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, run, true, default);
    var pending = await Service.BaselineAsync(_execution.Id, "hr-management", default);
    Assert.Equal(MongoBaselineState.Incomplete, pending.State);
    Assert.Equal(("after", "ativos"), (Assert.Single(pending.Queries).Missing, pending.Queries[0].Scenario));

    var second = await Service.StartSpecialistInvocationAsync(_execution.Id, default);
    var next = await Begin(second);
    var after = before with { Id = Guid.NewGuid(), ReviewId = next.Id, CapturedAt = DateTime.UtcNow.AddMinutes(-1),
      Work = new MongoExplainWork(20, 20, 20, "IXSCAN", "ix") };
    _captures.Add(after.Id, after);
    var submitted = await Service.SubmitAsync(next.Id, new("completed", "summary", "recommendation",
      [new("q", "Employee", "{}", "summary", "recommendation", "applied", before.Id, after.Id)]), default);
    await Service.RecordSpecialistInvocationAsync(_execution.Id, second, true, default);
    Assert.Equal(80, Assert.Single(submitted.Queries!).Comparison!.Work!.DocsReductionPercent);
    Assert.Equal(MongoBaselineState.Complete, (await Service.BaselineAsync(_execution.Id, "Management", default)).State);
  }
}
