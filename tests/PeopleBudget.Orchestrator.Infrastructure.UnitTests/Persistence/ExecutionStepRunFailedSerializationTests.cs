using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// A flag Failed do stepRun (RIC-132, F-01) precisa persistir: e ela que a
/// timeline usa para pintar falha em vez de "Concluida". Registros antigos (sem
/// o campo) devem desserializar em false.
/// </summary>
public class ExecutionStepRunFailedSerializationTests
{
  public ExecutionStepRunFailedSerializationTests() => MongoClassMapRegistration.Register();

  [Fact]
  public void RoundTrip_FailedStepRun_Survives()
  {
    var exec = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "s", "DRH-1 - T", "c", new List<string>());
    exec.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 4);
    exec.Fail("boom");

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(exec.ToBsonDocument());

    var run = Assert.Single(restored.StepRuns);
    Assert.True(run.Failed);
  }

  [Fact]
  public void Deserialize_LegacyStepRunWithoutFailed_DefaultsToFalse()
  {
    var exec = WorkflowExecution.Start(
      new WorkflowId(Guid.NewGuid()), "s", "DRH-1 - T", "c", new List<string>());
    exec.StartStepRun(Guid.NewGuid(), "ExpertDeveloper", 4);
    exec.Fail("boom");

    var doc = exec.ToBsonDocument();
    foreach (var run in doc["stepRuns"].AsBsonArray)
      run.AsBsonDocument.Remove("failed");

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(doc);

    Assert.False(Assert.Single(restored.StepRuns).Failed);
  }
}
