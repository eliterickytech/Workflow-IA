using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoWorkflowRepository. Colecao "workflows".
[Collection("mongo")]
public class MongoWorkflowRepositoryTests
{
  private readonly MongoWorkflowRepository _repository;

  public MongoWorkflowRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<WorkflowAggregate>("workflows");
    _repository = new MongoWorkflowRepository(fixture.Database);
  }

  private static WorkflowAggregate NewWorkflow(
    string name = "sdd-simple",
    EWorkflowType type = EWorkflowType.Simple,
    EWorkflowContext context = EWorkflowContext.General)
    => WorkflowAggregate.Create(name, "descricao", type, context, Guid.NewGuid());

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var workflow = NewWorkflow();

    await _repository.AddAsync(workflow);
    var found = await _repository.GetByIdAsync(workflow.Id);

    Assert.NotNull(found);
    Assert.Equal(workflow.Id, found!.Id);
    Assert.Equal("sdd-simple", found.Name);
    Assert.Equal(EWorkflowType.Simple, found.Type);
    Assert.Equal(EWorkflowContext.General, found.Context);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(WorkflowId.CreateNew()));
  }

  [Fact]
  public async Task FindOneAsync_ByTypeAndContext()
  {
    await _repository.AddAsync(NewWorkflow("a", EWorkflowType.Simple, EWorkflowContext.Backend));
    await _repository.AddAsync(NewWorkflow("b", EWorkflowType.Middle, EWorkflowContext.Frontend));

    var found = await _repository.FindOneAsync(
      new WorkflowByTypeAndContextSpecification(EWorkflowType.Middle, EWorkflowContext.Frontend));

    Assert.NotNull(found);
    Assert.Equal("b", found!.Name);
  }

  [Fact]
  public async Task FindAsync_ActiveSpecification()
  {
    await _repository.AddAsync(NewWorkflow("active"));
    var inactive = NewWorkflow("inactive");
    inactive.Deactivate();
    await _repository.AddAsync(inactive);

    var result = await _repository.FindAsync(new ActiveWorkflowSpecification());

    Assert.Single(result);
    Assert.Equal("active", result[0].Name);
  }

  [Fact]
  public async Task UpdateAsync_PersistsChanges()
  {
    var workflow = NewWorkflow();
    await _repository.AddAsync(workflow);

    workflow.Update("renamed", "nova desc", useRAG: false, enableCheckpoints: false);
    await _repository.UpdateAsync(workflow);

    var found = await _repository.GetByIdAsync(workflow.Id);
    Assert.Equal("renamed", found!.Name);
    Assert.False(found.UseRAG);
  }
}
