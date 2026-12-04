using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

[Collection("mongo")]
public class SddWorkflowMigrationTests(MongoFixture fixture)
{
  [Fact]
  public async Task MigrationDoesNotRenumberAnActiveSddExecution()
  {
    var workflows = fixture.Reset<BsonDocument>("workflows");
    var agents = fixture.Reset<BsonDocument>("agents");
    var executions = fixture.Reset<BsonDocument>("executions");
    var seed = SeedResources.ReadArray("workflows.json").OfType<BsonDocument>().Single(w => w.GetValue("catalogKey", "") == "sdd-simple");
    seed["steps"] = new BsonArray();
    await workflows.InsertOneAsync(seed);
    foreach (var name in new[] { "RequirementsAnalyst", "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" })
      await agents.InsertOneAsync(new BsonDocument { { "_id", M062_DbScripts.Id() }, { "name", name } });
    var active = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "workflowId", seed["_id"] }, { "status", "AwaitingApproval" } };
    await executions.InsertOneAsync(active);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    await Assert.ThrowsAsync<InvalidOperationException>(() => new M103_SddRequirementsFirst().UpAsync(context));
    Assert.Equal(seed, await workflows.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
    Assert.Equal(active, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
  }

  [Fact]
  public async Task RefinementLookupIsIsolatedByExecutionProject()
  {
    fixture.Reset<BsonDocument>("spec_refinements");
    var repository = new Infrastructure.Persistence.Repositories.MongoSpecRefinementRepository(fixture.Database);
    var project = Guid.NewGuid();
    var own = new Domain.Aggregates.SpecRefinement.SpecRefinement { ProjectId = project, IssueKey = "DRH-808", Mode = ESpecRefinementMode.Business, Artifact = "Proprio", Certainty = 80 };
    await repository.UpsertAsync(own);
    await repository.UpsertAsync(new() { ProjectId = Guid.NewGuid(), IssueKey = "DRH-808", Mode = ESpecRefinementMode.Business, Artifact = "Outro projeto", Certainty = 100 });
    Assert.Equal(own.Id, (await repository.GetByProjectIssueAsync(project, "DRH-808", ESpecRefinementMode.Business))!.Id);
    Assert.Null(await repository.GetByProjectIssueAsync(Guid.NewGuid(), "DRH-808", ESpecRefinementMode.Business));
  }

  [Fact]
  public async Task ConcurrentHumanDecisionsCannotOverwriteAnApprovedBranch()
  {
    fixture.Reset<BsonDocument>("executions");
    var repository = new Infrastructure.Persistence.Repositories.MongoWorkflowExecutionRepository(fixture.Database,
      Substitute.For<Application.Interfaces.Events.IDomainEventDispatcher>());
    var execution = WorkflowExecution.Start(Domain.ValueObjects.WorkflowId.CreateNew(), "s", "DRH-808", []);
    execution.RequireHumanHandoffs();
    foreach (var order in new[] { 2, 3 })
    {
      var run = execution.StartStepRun(null, "Implementador", order);
      execution.EndStepRun(null, "Implementador", order);
      execution.AwaitHumanHandoff(new(order, run.Id, "Implementador", [4], order, "Concluido", EStepVerdict.Delivered, "Conferir"));
    }
    await repository.AddAsync(execution);
    var backend = (await repository.GetByIdAsync(execution.Id))!;
    var frontend = (await repository.GetByIdAsync(execution.Id))!;
    backend.SelectHumanHandoff(2);
    backend.Approve("Backend aprovado", Guid.NewGuid());
    await repository.UpdateAsync(backend);
    frontend.SelectHumanHandoff(3);
    frontend.Approve("Frontend aprovado", Guid.NewGuid());
    await Assert.ThrowsAsync<Domain.Exceptions.DomainException>(() => repository.UpdateAsync(frontend));
    var persisted = (await repository.GetByIdAsync(execution.Id))!;
    Assert.Equal(2, Assert.Single(persisted.HumanHandoffApprovals).Handoff.StepOrder);
    Assert.Equal(3, persisted.PendingHumanHandoff!.StepOrder);
    persisted.Approve("Frontend aprovado apos atualizar", Guid.NewGuid());
    await repository.UpdateAsync(persisted);
    Assert.Equal(2, (await repository.GetByIdAsync(execution.Id))!.HumanHandoffApprovals.Count);
  }

  [Fact]
  public void ParallelHumanHandoffsSurviveReloadAndSelectOnlyTheDecidedBranch()
  {
    MongoClassMapRegistration.Register();
    var execution = WorkflowExecution.Start(Domain.ValueObjects.WorkflowId.CreateNew(), "s", "DRH-808", []);
    execution.RequireHumanHandoffs();
    foreach (var order in new[] { 2, 3 })
    {
      var run = execution.StartStepRun(null, order == 2 ? "ExpertDeveloper" : "FrontendSpecialist", order);
      execution.EndStepRun(null, run.AgentName, order);
      execution.AwaitHumanHandoff(new(order, run.Id, run.AgentName, [4], order, $"Entrega {order}", EStepVerdict.Delivered, "Conferir"));
    }
    var reloaded = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBsonDocument());
    Assert.True(reloaded.SelectHumanHandoff(3));
    reloaded.Approve("Frontend revisado", Guid.NewGuid());
    reloaded.RequeueForWorker();
    Assert.Equal(EExecutionStatus.AwaitingApproval, reloaded.Status);
    Assert.Equal(2, reloaded.PendingHumanHandoff!.StepOrder);
    reloaded = BsonSerializer.Deserialize<WorkflowExecution>(reloaded.ToBsonDocument());
    reloaded.Approve("Backend revisado", Guid.NewGuid());
    Assert.Equal(new[] { 4 }, reloaded.ConsumeReadyStepOrders());
    Assert.Equal(2, reloaded.HumanHandoffApprovals.Count);
  }

  [Fact]
  public async Task MigrationReplacesOnlySddGraph_Idempotently_PreservingCsUuidAndExecutionHistory()
  {
    MongoClassMapRegistration.Register();
    var workflows = fixture.Reset<BsonDocument>("workflows");
    var agents = fixture.Reset<BsonDocument>("agents");
    var executions = fixture.Reset<BsonDocument>("executions");
    var sdd = SeedResources.ReadArray("workflows.json").OfType<BsonDocument>().Single(w => w.GetValue("catalogKey", "") == "sdd-simple").DeepClone().AsBsonDocument;
    sdd["steps"] = new BsonArray();
    sdd["custom"] = "preservar";
    await workflows.InsertOneAsync(sdd);
    var other = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "catalogKey", "basic" }, { "description", "customizado" } };
    await workflows.InsertOneAsync(other);
    var history = new BsonDocument { { "_id", M062_DbScripts.Id() }, { "output", "nao alterar execucao existente" } };
    await executions.InsertOneAsync(history);
    var agentSeeds = SeedResources.ReadArray("agents.json").OfType<BsonDocument>().Where(a => a["name"] is BsonString name
      && new[] { "RequirementsAnalyst", "ExpertDeveloper", "FrontendSpecialist", "CodeReviewer", "ProductOwnerFinal" }.Contains(name.Value)).ToList();
    foreach (var a in agentSeeds)
    {
      a["_id"] = M062_DbScripts.Id();
      a["instructions"].AsBsonArray.Add(new BsonDocument { { "category", "custom" }, { "content", "manter" } });
    }
    await agents.InsertManyAsync(agentSeeds);
    var context = Substitute.For<IMongoMigrationContext>();
    context.Database.Returns(fixture.Database);
    var migration = new M103_SddRequirementsFirst();
    await migration.UpAsync(context);
    var first = await workflows.Find(new BsonDocument("catalogKey", "sdd-simple")).SingleAsync();
    var analyst = await agents.Find(new BsonDocument("name", "RequirementsAnalyst")).SingleAsync();
    await migration.UpAsync(context);
    Assert.Equal(first, await workflows.Find(new BsonDocument("catalogKey", "sdd-simple")).SingleAsync());
    Assert.Equal(analyst, await agents.Find(new BsonDocument("name", "RequirementsAnalyst")).SingleAsync());
    Assert.Equal(other, await workflows.Find(new BsonDocument("catalogKey", "basic")).SingleAsync());
    Assert.Equal(history, await executions.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync());
    Assert.Equal("preservar", first["custom"]);
    first.Remove("custom");
    var workflow = BsonSerializer.Deserialize<Workflow>(first);
    Assert.True(workflow.ParallelFanOut);
    Assert.True(workflow.HumanHandoffsRequired);
    Assert.Equal(new[] { "RequirementsAnalyst", "ExpertDeveloper", "FrontendSpecialist", "", "CodeReviewer", "ProductOwnerFinal" }, workflow.Steps.OrderBy(s => s.Order).Select(s => s.AgentName));
    var entry = workflow.Steps.Single(s => s.Order == 1);
    Assert.Equal(new[] { 2, 3 }, WorkflowHandoffPolicy.Targets(workflow, entry,
      new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["backend", "frontend"] }));
    Assert.Equal(new[] { 3 }, WorkflowHandoffPolicy.Targets(workflow, entry,
      new Dictionary<string, IReadOnlyList<string>> { ["scope"] = ["frontend"] }));
    Assert.Equal(new[] { 1 }, WorkflowHandoffPolicy.Targets(workflow, entry, null));
    Assert.Equal(EStepType.Join, workflow.Steps.Single(s => s.Order == 4).StepType);
    Assert.All(first["steps"].AsBsonArray, s => Assert.Equal(BsonBinarySubType.UuidLegacy, s["_id"].AsBsonBinaryData.SubType));
    Assert.Contains(analyst["instructions"].AsBsonArray, i => i["category"] == "custom");
  }
}
