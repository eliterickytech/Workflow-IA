using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

using ToolAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Tool.Tool;

/// <summary>
/// <c>whenToUse</c> e <c>example</c> da tool: o round-trip preserva os textos e o documento
/// gravado antes dos campos le como texto vazio, nao como nulo.
/// </summary>
public class ToolUsageGuideSerializationTests
{
  public ToolUsageGuideSerializationTests() => MongoClassMapRegistration.Register();

  [Fact]
  public void RoundTrip_WhenToUseAndExample_Survive()
  {
    var tool = ToolAggregate.Create("jira_get_issue", Guid.NewGuid(), content: "Busca", whenToUse: "Ao comecar", example: "DRH-1");

    var restored = BsonSerializer.Deserialize<ToolAggregate>(tool.ToBsonDocument());

    Assert.Equal("Ao comecar", restored.WhenToUse);
    Assert.Equal("DRH-1", restored.Example);
  }

  [Fact]
  public void Deserialize_LegacyWithoutGuide_DefaultsToEmpty()
  {
    var doc = ToolAggregate.Create("jira_get_issue", Guid.NewGuid(), whenToUse: "x", example: "y").ToBsonDocument();
    doc.Remove("whenToUse");
    doc.Remove("example");

    var restored = BsonSerializer.Deserialize<ToolAggregate>(doc);

    Assert.Equal(string.Empty, restored.WhenToUse);
    Assert.Equal(string.Empty, restored.Example);
  }
}
