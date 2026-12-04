using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// Os agentes semeados tem instrucoes SEM o back-reference agentId (o campo esta
/// ausente no documento). Ao carregar, AgentInstruction.AgentId vira null; ao
/// salvar o agente de novo, o AgentIdSerializer serializava esse null com
/// NullReferenceException. O serializer deve tratar null (paridade com
/// AiProviderIdSerializer / PrerequisiteIdSerializer).
/// </summary>
public class AgentInstructionNullAgentIdSerializationTests
{
  public AgentInstructionNullAgentIdSerializationTests() => MongoClassMapRegistration.Register();

  [Fact]
  public void ReSerialize_AgentWithInstructionMissingAgentId_DoesNotThrow()
  {
    var agent = Agent.Create("Architect", "desc", Guid.NewGuid());
    agent.AddInstruction("role", "Voce e o arquiteto.", 1);

    var doc = agent.ToBsonDocument();
    foreach (var instruction in doc["instructions"].AsBsonArray)
      instruction.AsBsonDocument.Remove("agentId");

    var restored = BsonSerializer.Deserialize<Agent>(doc);
    var reserialized = restored.ToBsonDocument();
    var restoredAgain = BsonSerializer.Deserialize<Agent>(reserialized);

    Assert.Single(restored.Instructions);
    Assert.Null(Assert.Single(restored.Instructions).AgentId);
    Assert.Single(restoredAgain.Instructions);
  }
}
