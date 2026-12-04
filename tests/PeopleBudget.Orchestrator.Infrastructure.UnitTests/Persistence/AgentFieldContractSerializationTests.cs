using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Agent;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// O class map de Agent mapeia campos privados EXPLICITAMENTE: um campo novo que
/// nao entre na lista simplesmente nao persiste, e sem sintoma visivel ate
/// alguem ler o dado de volta.
/// </summary>
public class AgentFieldContractSerializationTests
{
  public AgentFieldContractSerializationTests() => MongoClassMapRegistration.Register();

  private static Agent NewAgent() => Agent.Create("Architect", "desc", Guid.NewGuid());

  [Fact]
  public void RoundTrip_FieldContract_SurvivesSerialization()
  {
    var agent = NewAgent();
    agent.ReplaceFields(
      new[]
      {
        new AgentFieldSpec("scope", EAgentFieldType.List, true, new[] { "backend", "frontend" }, "Areas."),
        new AgentFieldSpec("risk", EAgentFieldType.Text, false, Array.Empty<string>(), "Risco.")
      },
      Guid.NewGuid());

    var restored = BsonSerializer.Deserialize<Agent>(agent.ToBsonDocument());

    Assert.Equal(2, restored.Fields.Count);
    var scope = restored.Fields.First(f => f.Name == "scope");
    Assert.Equal(EAgentFieldType.List, scope.Type);
    Assert.True(scope.Required);
    Assert.Equal(new[] { "backend", "frontend" }, scope.AllowedValues);
    Assert.Equal("Areas.", scope.Description);
  }

  [Fact]
  public void Serialize_FieldContract_UsesFieldsElement()
  {
    var agent = NewAgent();
    agent.ReplaceFields(
      new[] { new AgentFieldSpec("scope", EAgentFieldType.List, true, Array.Empty<string>(), "") },
      Guid.NewGuid());

    Assert.True(agent.ToBsonDocument().Contains("fields"));
  }

  /// <summary>Agente gravado antes do contrato existir precisa continuar
  /// carregando, com contrato vazio.</summary>
  [Fact]
  public void Deserialize_LegacyAgentWithoutFields_YieldsEmptyContract()
  {
    var document = NewAgent().ToBsonDocument();
    document.Remove("fields");

    var restored = BsonSerializer.Deserialize<Agent>(document);

    Assert.Empty(restored.Fields);
  }

  /// <summary>Outputs (arquivos) e Fields (campos) sao contratos distintos e
  /// persistem em elementos distintos.</summary>
  [Fact]
  public void RoundTrip_OutputsAndFields_StayIndependent()
  {
    var agent = NewAgent();
    agent.ReplaceOutputs(new[] { new AgentOutput("spec.md", "documentation", true, "d") }, Guid.NewGuid());
    agent.ReplaceFields(
      new[] { new AgentFieldSpec("scope", EAgentFieldType.List, true, Array.Empty<string>(), "") },
      Guid.NewGuid());

    var document = agent.ToBsonDocument();
    var restored = BsonSerializer.Deserialize<Agent>(document);

    Assert.True(document.Contains("outputs"));
    Assert.True(document.Contains("fields"));
    Assert.Equal("spec.md", Assert.Single(restored.Outputs).Name);
    Assert.Equal("scope", Assert.Single(restored.Fields).Name);
  }
}
