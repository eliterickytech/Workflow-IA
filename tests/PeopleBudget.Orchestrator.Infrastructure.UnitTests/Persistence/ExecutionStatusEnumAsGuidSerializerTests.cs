using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Serializers;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

// ExecutionStatusEnumAsGuidSerializer: enum <-> Guid (BinData CSUUID) do catalogo.
// Round-trip via BsonDocumentWriter/Reader (sem Mongo).
public class ExecutionStatusEnumAsGuidSerializerTests
{
  static ExecutionStatusEnumAsGuidSerializerTests()
  {
    // Garante GuidRepresentationMode.V3 + serializers registrados (idempotente).
    MongoClassMapRegistration.Register();
  }

  private static readonly ExecutionStatusEnumAsGuidSerializer Serializer = new();

  private static BsonValue Serialize(EExecutionStatus value)
  {
    var doc = new BsonDocument();
    using var writer = new BsonDocumentWriter(doc);
    writer.WriteStartDocument();
    writer.WriteName("statusId");
    Serializer.Serialize(BsonSerializationContext.CreateRoot(writer), new BsonSerializationArgs(), value);
    writer.WriteEndDocument();
    return doc["statusId"];
  }

  private static EExecutionStatus Deserialize(BsonDocument doc)
  {
    using var reader = new BsonDocumentReader(doc);
    reader.ReadStartDocument();
    reader.ReadName();
    var result = Serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), new BsonDeserializationArgs());
    reader.ReadEndDocument();
    return result;
  }

  [Theory]
  [InlineData(EExecutionStatus.Pending)]
  [InlineData(EExecutionStatus.Running)]
  [InlineData(EExecutionStatus.Completed)]
  [InlineData(EExecutionStatus.Failed)]
  [InlineData(EExecutionStatus.AwaitingApproval)]
  [InlineData(EExecutionStatus.Rejected)]
  public void RoundTrip_PreservesStatus(EExecutionStatus status)
  {
    var doc = new BsonDocument("statusId", Serialize(status));

    var result = Deserialize(doc);

    Assert.Equal(status, result);
  }

  [Fact]
  public void Serialize_WritesBinaryGuidMatchingCatalog()
  {
    var value = Serialize(EExecutionStatus.Completed);

    Assert.Equal(BsonType.Binary, value.BsonType);
    var guid = value.AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy);
    Assert.Equal(ExecutionStatusCatalog.CompletedId, guid);
  }

  [Fact]
  public void Deserialize_Null_ReturnsPending()
  {
    var doc = new BsonDocument("statusId", BsonNull.Value);

    var result = Deserialize(doc);

    Assert.Equal(EExecutionStatus.Pending, result);
  }
}
