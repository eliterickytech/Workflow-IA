using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// Os campos do envelope entraram em ExecutionStepResult como propriedades
/// opcionais fora da lista posicional do record, justamente para que documentos
/// gravados antes deles continuem desserializando sem backfill nem migration.
/// Estes testes provam essa compatibilidade.
/// </summary>
public class ExecutionStepResultEnvelopeSerializationTests
{
  public ExecutionStepResultEnvelopeSerializationTests() => MongoClassMapRegistration.Register();

  private static ExecutionStepResult NewStepResult() => new(
    Guid.NewGuid(),
    AgentId.CreateNew(),
    "Dev",
    1,
    10,
    0.25m,
    "output",
    DateTime.UtcNow);

  /// <summary>Simula um documento legado removendo do BSON os campos que ainda
  /// nao existiam quando ele foi gravado.</summary>
  [Fact]
  public void Deserialize_DocumentWithoutEnvelopeFields_FallsBackToDefaults()
  {
    var document = NewStepResult().ToBsonDocument();
    document.Remove(nameof(ExecutionStepResult.Verdict));
    document.Remove(nameof(ExecutionStepResult.Fields));
    document.Remove(nameof(ExecutionStepResult.Feedback));

    var restored = BsonSerializer.Deserialize<ExecutionStepResult>(document);

    Assert.Equal(EStepVerdict.None, restored.Verdict);
    Assert.Null(restored.Fields);
    Assert.Null(restored.Feedback);
    Assert.Equal("output", restored.Output);
  }

  [Fact]
  public void RoundTrip_WithEnvelopeFields_PreservesVerdictFieldsAndFeedback()
  {
    var original = NewStepResult() with
    {
      Verdict = EStepVerdict.Adjust,
      Feedback = "faltou teste",
      Fields = new Dictionary<string, IReadOnlyList<string>>
      {
        ["scope"] = new[] { "backend", "frontend" }
      }
    };

    var restored = BsonSerializer.Deserialize<ExecutionStepResult>(original.ToBsonDocument());

    Assert.Equal(EStepVerdict.Adjust, restored.Verdict);
    Assert.Equal("faltou teste", restored.Feedback);
    Assert.Equal(new[] { "backend", "frontend" }, restored.Fields!["scope"]);
  }

  [Fact]
  public void RoundTrip_LoopIterationCounters_SurviveSerialization()
  {
    var execution = WorkflowExecution.Start(WorkflowId.CreateNew(), "s", "a", "c", new List<string>());
    var from = Guid.NewGuid();
    var to = Guid.NewGuid();
    execution.RegisterEdgeTraversal(from, to);
    execution.RegisterEdgeTraversal(from, to);

    var restored = BsonSerializer.Deserialize<WorkflowExecution>(execution.ToBsonDocument());

    Assert.Equal(2, restored.EdgeTraversalCount(from, to));
  }
}
