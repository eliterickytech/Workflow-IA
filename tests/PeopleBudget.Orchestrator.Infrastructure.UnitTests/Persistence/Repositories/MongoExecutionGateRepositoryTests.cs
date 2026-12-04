using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence.Repositories;

// Teste de INTEGRACAO do MongoExecutionGateRepository. Colecao "execution_gates".
// O repo escreve via colecao tipada e le via BsonDocument (filtro por CSUUID).
[Collection("mongo")]
public class MongoExecutionGateRepositoryTests
{
  private readonly MongoExecutionGateRepository _repository;

  public MongoExecutionGateRepositoryTests(MongoFixture fixture)
  {
    fixture.Reset<ExecutionGate>("execution_gates");
    _repository = new MongoExecutionGateRepository(fixture.Database);
  }

  private static ExecutionGate NewGate(
    Guid? executionId = null,
    Guid? activityId = null,
    string gateName = "mesa-redonda")
    => ExecutionGate.Request(
      executionId ?? Guid.NewGuid(),
      activityId ?? Guid.NewGuid(),
      gateName,
      "{\"votos\":1}",
      "hook");

  [Fact]
  public async Task AddAsync_ThenGetById_RoundTrips()
  {
    var gate = NewGate();

    await _repository.AddAsync(gate);
    var found = await _repository.GetByIdAsync(gate.Id);

    Assert.NotNull(found);
    Assert.Equal(gate.Id, found!.Id);
    Assert.Equal(gate.ExecutionId, found.ExecutionId);
    Assert.Equal("mesa-redonda", found.GateName);
    Assert.Equal(EGateStatus.Pending, found.Status);
  }

  [Fact]
  public async Task GetByIdAsync_WhenMissing_ReturnsNull()
  {
    Assert.Null(await _repository.GetByIdAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task GetActiveAsync_ReturnsPendingGate()
  {
    var executionId = Guid.NewGuid();
    var gate = NewGate(executionId: executionId, gateName: "po-final");
    await _repository.AddAsync(gate);

    var found = await _repository.GetActiveAsync(executionId, "po-final");

    Assert.NotNull(found);
    Assert.Equal(gate.Id, found!.Id);
  }

  [Fact]
  public async Task GetActiveAsync_WhenDecided_ReturnsNull()
  {
    var executionId = Guid.NewGuid();
    var gate = NewGate(executionId: executionId, gateName: "po-final");
    gate.Decide("approved", null, Guid.NewGuid());
    await _repository.AddAsync(gate);

    Assert.Null(await _repository.GetActiveAsync(executionId, "po-final"));
  }

  [Fact]
  public async Task ListByExecutionAsync_ReturnsGatesOfExecution()
  {
    var executionId = Guid.NewGuid();
    await _repository.AddAsync(NewGate(executionId: executionId, gateName: "g1"));
    await _repository.AddAsync(NewGate(executionId: executionId, gateName: "g2"));
    await _repository.AddAsync(NewGate()); // outra execucao

    var result = await _repository.ListByExecutionAsync(executionId);

    Assert.Equal(2, result.Count);
  }

  [Fact]
  public async Task ListByActivityAsync_ReturnsGatesOfActivity()
  {
    var activityId = Guid.NewGuid();
    await _repository.AddAsync(NewGate(activityId: activityId));
    await _repository.AddAsync(NewGate());

    var result = await _repository.ListByActivityAsync(activityId);

    Assert.Single(result);
  }

  [Fact]
  public async Task ListPendingAsync_ReturnsOnlyPending()
  {
    await _repository.AddAsync(NewGate(gateName: "pending-1"));

    var decided = NewGate(gateName: "decided-1");
    decided.Decide("approved", "ok", Guid.NewGuid());
    await _repository.AddAsync(decided);

    var result = await _repository.ListPendingAsync();

    Assert.Single(result);
    Assert.Equal("pending-1", result[0].GateName);
  }

  [Fact]
  public async Task UpdateAsync_PersistsDecision()
  {
    var gate = NewGate();
    await _repository.AddAsync(gate);

    gate.Decide("ENTREGUE", "tudo certo", Guid.NewGuid());
    await _repository.UpdateAsync(gate);

    var found = await _repository.GetByIdAsync(gate.Id);
    Assert.Equal(EGateStatus.Decided, found!.Status);
    Assert.Equal("ENTREGUE", found.Verdict);
  }
}
