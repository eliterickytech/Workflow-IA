using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

/// <summary>
/// A flag ParallelFanOut (RIC-129) e uma propriedade publica com setter privado,
/// coberta pelo AutoMap. Estes testes travam o round-trip: liga/desliga e a
/// leitura de um documento legado (sem o campo) caindo no padrao false.
/// </summary>
public class WorkflowParallelFanOutSerializationTests
{
  public WorkflowParallelFanOutSerializationTests() => MongoClassMapRegistration.Register();

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void RoundTrip_ParallelFanOut_Survives(bool parallelFanOut)
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid(),
      useRAG: true, enableCheckpoints: true, parallelFanOut: parallelFanOut);

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(workflow.ToBsonDocument());

    Assert.Equal(parallelFanOut, restored.ParallelFanOut);
  }

  [Fact]
  public void Deserialize_LegacyWithoutParallelFanOut_DefaultsToFalse()
  {
    var workflow = WorkflowAggregate.Create(
      "wf", "desc", EWorkflowType.FullGraph, EWorkflowContext.General, Guid.NewGuid(),
      useRAG: true, enableCheckpoints: true, parallelFanOut: true);

    var doc = workflow.ToBsonDocument();
    doc.Remove("parallelFanOut");

    var restored = BsonSerializer.Deserialize<WorkflowAggregate>(doc);

    Assert.False(restored.ParallelFanOut);
  }
}
