using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

// MongoClassMapRegistration.Register e o ponto unico (idempotente) que registra os
// class maps e serializers de VO/Guid. Cobrimos a idempotencia e um round-trip do
// FlexibleGuidSerializer (registrado globalmente) para Guid cru.
public class MongoClassMapRegistrationTests
{
  [Fact]
  public void Register_IsIdempotent()
  {
    // Multiplas chamadas nao devem lancar (serializers ja registrados).
    MongoClassMapRegistration.Register();
    MongoClassMapRegistration.Register();
  }

  [Fact]
  public void FlexibleGuidSerializer_RoundTripsGuidAsBinary()
  {
    MongoClassMapRegistration.Register();
    var serializer = BsonSerializer.LookupSerializer<Guid>();
    var original = Guid.NewGuid();

    var doc = new BsonDocument();
    using (var writer = new BsonDocumentWriter(doc))
    {
      writer.WriteStartDocument();
      writer.WriteName("v");
      serializer.Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs(), original);
      writer.WriteEndDocument();
    }

    Assert.Equal(BsonType.Binary, doc["v"].BsonType);

    Guid roundTripped;
    using (var reader = new BsonDocumentReader(doc))
    {
      reader.ReadStartDocument();
      reader.ReadName();
      roundTripped = serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), new BsonDeserializationArgs());
      reader.ReadEndDocument();
    }

    Assert.Equal(original, roundTripped);
  }

  // WorkflowStep.NextStepIdOnSuccess/OnFailure e SubProjectPath.SubProjectId sao
  // anulaveis: o BsonClassMapSerializer entrega null direto ao serializer do VO,
  // que precisa gravar BsonNull e ler de volta como null (regressao do NRE na
  // gravacao de steps terminais).
  [Fact]
  public void WorkflowStepIdSerializer_RoundTripsNull()
    => AssertNullRoundTrip<WorkflowStepId>();

  [Fact]
  public void SubProjectIdSerializer_RoundTripsNull()
    => AssertNullRoundTrip<SubProjectId>();

  private static void AssertNullRoundTrip<T>() where T : class
  {
    MongoClassMapRegistration.Register();
    var serializer = BsonSerializer.LookupSerializer<T>();

    var doc = new BsonDocument();
    using (var writer = new BsonDocumentWriter(doc))
    {
      writer.WriteStartDocument();
      writer.WriteName("v");
      serializer.Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs(), null!);
      writer.WriteEndDocument();
    }

    Assert.Equal(BsonType.Null, doc["v"].BsonType);

    T? roundTripped;
    using (var reader = new BsonDocumentReader(doc))
    {
      reader.ReadStartDocument();
      reader.ReadName();
      roundTripped = serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), new BsonDeserializationArgs());
      reader.ReadEndDocument();
    }

    Assert.Null(roundTripped);
  }
}
