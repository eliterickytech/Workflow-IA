using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;
using PeopleBudget.Orchestrator.Migrations.Scripts;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

/// <summary>
/// M074: vinculo de usuario gravado no projeto da sessao de quem cadastrou passa para o projeto das
/// equipes (move ou mescla), vinculo com equipes de projetos diferentes fica como esta, e a segunda
/// execucao nao muda nada.
/// </summary>
[Collection("mongo")]
public class UserMembershipSquadProjectMigrationTests(MongoFixture fixture) : IDisposable
{
  private readonly IMongoDatabase _database = fixture.Database.Client.GetDatabase("m074_" + Guid.NewGuid().ToString("N"));
  private IMongoCollection<BsonDocument> Users => _database.GetCollection<BsonDocument>("users");
  private IMongoCollection<BsonDocument> Squads => _database.GetCollection<BsonDocument>("squads");
  private Task Run() => new M074_UserMembershipSquadProject().UpAsync(new MongoMigrationContext(_database, new ConfigurationBuilder().Build()));
  public void Dispose() => _database.Client.DropDatabase(_database.DatabaseNamespace.DatabaseName);

  private static BsonBinaryData Id() => new(Guid.NewGuid(), GuidRepresentation.CSharpLegacy);

  private static BsonArray Refs(string field, params BsonValue[] ids)
    => new(ids.Select(id => new BsonDocument { { "_id", Id() }, { field, id } }));

  private static BsonDocument Membership(string email, BsonValue projectId, BsonValue[] squads, params BsonValue[] roles) => new()
  {
    { "_id", Id() }, { "projectId", projectId }, { "email", email }, { "displayName", email },
    { "isActive", true }, { "squadIds", Refs("squadId", squads) }, { "roleIds", Refs("roleId", roles) },
  };

  private static BsonDocument User(params BsonDocument[] memberships) => new() { { "_id", Id() }, { "projects", new BsonArray(memberships) } };

  private async Task<BsonDocument> Squad(BsonValue? projectId)
  {
    var squad = new BsonDocument { { "_id", Id() }, { "name", "s" }, { "projectId", projectId ?? BsonNull.Value } };
    await Squads.InsertOneAsync(squad);
    return squad;
  }

  private async Task<BsonDocument> Reload(BsonDocument user) => await Users.Find(Builders<BsonDocument>.Filter.Eq("_id", user["_id"])).SingleAsync();

  private static IEnumerable<BsonValue> Ids(BsonDocument membership, string array, string field)
    => membership[array].AsBsonArray.Select(r => r[field]);

  [Fact]
  public async Task MovesMergesIgnoresMixedAndIsIdempotent()
  {
    var peopleBudget = Id();
    var taf = Id();
    var tafSquad = await Squad(taf);
    var pbSquad = await Squad(peopleBudget);
    var global = await Squad(null);
    var roleA = Id();
    var roleB = Id();

    var moved = User(Membership("souza@x.com", peopleBudget, [tafSquad["_id"], global["_id"]], roleA));
    var merged = User(
      Membership("dup@x.com", taf, [tafSquad["_id"]], roleA),
      Membership("dup@x.com", peopleBudget, [tafSquad["_id"], global["_id"]], roleA, roleB));
    var mixed = User(Membership("misto@x.com", peopleBudget, [tafSquad["_id"], pbSquad["_id"]], roleA));
    var correct = User(Membership("ok@x.com", peopleBudget, [pbSquad["_id"]], roleA));
    await Users.InsertManyAsync([moved, merged, mixed, correct]);

    await Run();
    var first = await Users.Find(FilterDefinition<BsonDocument>.Empty).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();
    await Run();
    var second = await Users.Find(FilterDefinition<BsonDocument>.Empty).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();

    var movedMembership = (await Reload(moved))["projects"].AsBsonArray.Single().AsBsonDocument;
    Assert.Equal(taf, movedMembership["projectId"]);
    Assert.Equal(moved["projects"][0]["_id"], movedMembership["_id"]);
    Assert.Equal([roleA], Ids(movedMembership, "roleIds", "roleId"));

    var mergedMembership = (await Reload(merged))["projects"].AsBsonArray.Single().AsBsonDocument;
    Assert.Equal(taf, mergedMembership["projectId"]);
    Assert.Equal(new HashSet<BsonValue> { tafSquad["_id"], global["_id"] }, Ids(mergedMembership, "squadIds", "squadId").ToHashSet());
    Assert.Equal(new HashSet<BsonValue> { roleA, roleB }, Ids(mergedMembership, "roleIds", "roleId").ToHashSet());
    Assert.Equal(2, mergedMembership["squadIds"].AsBsonArray.Count);
    Assert.All(mergedMembership["roleIds"].AsBsonArray, r => Assert.Equal(BsonBinarySubType.UuidLegacy, r["_id"].AsBsonBinaryData.SubType));

    Assert.Equal(mixed, await Reload(mixed));
    Assert.Equal(correct, await Reload(correct));
    Assert.Equal(first, second);
  }
}
