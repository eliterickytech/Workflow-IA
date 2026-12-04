using System.Text.Json;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;
using PeopleBudget.Orchestrator.Infrastructure.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DbScripts;

/// <summary>
/// Placeholders e conversao de parametro. O ponto que importa: o valor entra como BSON do tipo
/// declarado (GUID sempre CSUUID), nunca como texto colado no script.
/// </summary>
public class DbScriptTemplateTests
{
  private const string CycleId = "C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898";

  private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();
  private static DbScriptParameter Param(string name, string type) => new(name, type, true, null, null);

  [Fact]
  public void Convert_Guid_ShouldVirarCsuuidLegacy()
  {
    var (value, canonical) = DbScriptTemplate.Convert(Param("BudgetCycleId", "guid"), Json($"\"{CycleId.ToLowerInvariant()}\""));

    var binary = Assert.IsType<BsonBinaryData>(value);
    Assert.Equal(BsonBinarySubType.UuidLegacy, binary.SubType);
    Assert.Equal(Guid.Parse(CycleId), binary.ToGuid(GuidRepresentation.CSharpLegacy));
    Assert.Equal($"\"{CycleId}\"", canonical);
  }

  [Fact]
  public void Convert_GuidEscritoComoCsuuid_ShouldAceitar()
  {
    var (value, _) = DbScriptTemplate.Convert(Param("Id", "guid"), Json($"\"CSUUID(\\\"{CycleId}\\\")\""));
    Assert.Equal(Guid.Parse(CycleId), value.AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy));
  }

  [Fact]
  public void Convert_ListaDeGuidSeparadaPorVirgula_ShouldVirarArrayDeCsuuid()
  {
    var (value, canonical) = DbScriptTemplate.Convert(Param("Ids", "guid[]"),
      Json("\"2CD1D1F5-7CF3-4960-98C7-A870D769094E, " + CycleId + "\""));

    var array = value.AsBsonArray;
    Assert.Equal(2, array.Count);
    Assert.All(array, item => Assert.Equal(BsonBinarySubType.UuidLegacy, item.AsBsonBinaryData.SubType));
    Assert.Contains(CycleId, canonical);
  }

  [Fact]
  public void Convert_ListaDeInteirosEmArray_ShouldVirarArrayNumerico()
  {
    var (value, _) = DbScriptTemplate.Convert(Param("Status", "int[]"), Json("[3, 4, \"5\"]"));
    Assert.Equal(new BsonArray { 3, 4, 5 }, value);
  }

  [Fact]
  public void Convert_GuidInvalido_ShouldExplicarQualParametro()
  {
    var ex = Assert.Throws<ArgumentException>(() => DbScriptTemplate.Convert(Param("BudgetCycleId", "guid"), Json("\"abc\"")));
    Assert.Contains("BudgetCycleId", ex.Message);
  }

  [Fact]
  public void Resolve_ParamETextoMalicioso_ShouldFicarComoTextoSemVirarOperador()
  {
    var node = DbScriptTemplate.Parse("""{"Name":{"$param":"Nome"}}""", "filtro");
    var malicious = "{\"$where\":\"sleep(1000)\"}";
    var resolved = DbScriptTemplate.Resolve(node, new Dictionary<string, BsonValue> { ["Nome"] = malicious }).AsBsonDocument;

    Assert.Equal(malicious, resolved["Name"].AsString);
  }

  [Fact]
  public void Resolve_OptionalSemValor_ShouldRemoverAChave()
  {
    var node = DbScriptTemplate.Parse(
      """{"Active":true,"Status":{"$optional":"Status","value":{"$in":{"$param":"Status"}}}}""", "filtro");

    var semStatus = DbScriptTemplate.Resolve(node, new Dictionary<string, BsonValue>()).AsBsonDocument;
    var comStatus = DbScriptTemplate.Resolve(node, new Dictionary<string, BsonValue> { ["Status"] = new BsonArray { 3, 4 } }).AsBsonDocument;

    Assert.False(semStatus.Contains("Status"));
    Assert.Equal(new BsonDocument("$in", new BsonArray { 3, 4 }), comStatus["Status"]);
  }

  [Fact]
  public void Resolve_ParamObrigatorioAusente_ShouldFalhar()
  {
    var node = DbScriptTemplate.Parse("""{"BudgetCycleId":{"$param":"BudgetCycleId"}}""", "filtro");
    Assert.Throws<ArgumentException>(() => DbScriptTemplate.Resolve(node, new Dictionary<string, BsonValue>()));
  }

  [Fact]
  public void Resolve_FromStep_ShouldTrazerOsValoresDoPassoAnterior()
  {
    var node = DbScriptTemplate.Parse("""{"_id":{"$in":{"$fromStep":"divergentes","field":"_id"}}}""", "filtro");
    var ids = new BsonArray { 1, 2, 3 };

    var resolved = DbScriptTemplate.Resolve(node, new Dictionary<string, BsonValue>(),
      (step, field) => step == "divergentes" && field == "_id" ? ids : throw new InvalidOperationException());

    Assert.Equal(new BsonDocument("$in", ids), resolved["_id"]);
  }

  [Fact]
  public void Parse_AceitaCsuuidLiteralNoJson()
  {
    var node = DbScriptTemplate.Parse($$"""{"CompanyGroupId": CSUUID("{{CycleId}}")}""", "filtro").AsBsonDocument;
    Assert.Equal(Guid.Parse(CycleId), node["CompanyGroupId"].AsBsonBinaryData.ToGuid(GuidRepresentation.CSharpLegacy));
  }

  [Fact]
  public void ParametersUsed_ShouldListarParamEOptional()
  {
    var node = DbScriptTemplate.Parse(
      """[{"$match":{"A":{"$param":"A"},"B":{"$optional":"B","value":{"$param":"B"}}}}]""", "pipeline");
    Assert.Equal(new[] { "A", "B" }, DbScriptTemplate.ParametersUsed(node).OrderBy(n => n));
  }
}
