using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Serializers;

/// <summary>
/// Serializa <see cref="EExecutionStatus"/> como BinData CSUUID (subtype 3)
/// no campo `statusId`. Source-of-truth da execucao e o Guid catalogado em
/// <see cref="ExecutionStatusCatalog"/> — o campo string `status` legado nao
/// existe mais no doc Mongo.
/// </summary>
public class ExecutionStatusEnumAsGuidSerializer : SerializerBase<EExecutionStatus>
{
  private static readonly GuidSerializer _guidSerializer =
    new GuidSerializer(GuidRepresentation.CSharpLegacy);

  public override EExecutionStatus Deserialize(
    BsonDeserializationContext context, BsonDeserializationArgs args)
  {
    var bsonType = context.Reader.GetCurrentBsonType();
    if (bsonType == BsonType.Null)
    {
      context.Reader.ReadNull();
      return EExecutionStatus.Pending;
    }

    var guid = _guidSerializer.Deserialize(context, args);
    return ExecutionStatusCatalog.GetEnum(guid);
  }

  public override void Serialize(
    BsonSerializationContext context, BsonSerializationArgs args, EExecutionStatus value)
  {
    var guid = ExecutionStatusCatalog.GetId(value);
    _guidSerializer.Serialize(context, args, guid);
  }
}
