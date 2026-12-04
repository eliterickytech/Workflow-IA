using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Domain.Aggregates.User;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;

public class MongoUserRepository : IUserRepository
{
  private readonly IMongoCollection<User> _collection;

  public MongoUserRepository(IMongoDatabase database)
  {
    _collection = database.GetCollection<User>("users");
  }

  /// <summary>Filtro robusto por `_id` que aceita os 3 formatos historicos
  /// observados na coleção users: BinData subtype 3 (CSharpLegacy/CSUUID — padrão atual),
  /// BinData subtype 4 (Standard — de seeds antigos) e string (de migrations
  /// antigas). Sem isso, doc inserido em uma representacao e procurado em
  /// outra retorna null. Vide memoria mongo_guid_id_serializer.</summary>
  private static FilterDefinition<User> IdFilter(UserId id)
  {
    var guid = id.Value;
    return Builders<User>.Filter.In("_id", new BsonValue[]
    {
      new BsonBinaryData(guid, GuidRepresentation.CSharpLegacy),
      new BsonBinaryData(guid, GuidRepresentation.Standard),
      new BsonString(guid.ToString()),
    });
  }

  public async Task<User?> GetByIdAsync(UserId id, CancellationToken ct = default)
    => await _collection.Find(IdFilter(id)).FirstOrDefaultAsync(ct);

  public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
  {
    var normalized = email.Trim().ToLowerInvariant();
    return await _collection.Find(Builders<User>.Filter.Eq("projects.email", normalized)).FirstOrDefaultAsync(ct);
  }

  public async Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct = default)
    => await _collection.Find(Builders<User>.Filter.Eq("projects.googleId", googleId)).FirstOrDefaultAsync(ct);

  public async Task<User?> GetByPasswordSetupTokenHashAsync(string tokenHash, CancellationToken ct = default)
    => await _collection.Find(Builders<User>.Filter.Eq("projects.passwordSetupTokenHash", tokenHash)).FirstOrDefaultAsync(ct);

  public Task AddAsync(User user, CancellationToken ct = default)
    => _collection.InsertOneAsync(user, cancellationToken: ct);

  public async Task UpdateAsync(User user, CancellationToken ct = default)
  {
    var doc = user.ToBsonDocument();
    doc.Remove("_id");
    var update = new BsonDocument("$set", doc);
    await _collection.UpdateOneAsync(IdFilter(user.Id), update, cancellationToken: ct);
  }

  public Task DeleteAsync(UserId id, CancellationToken ct = default)
    => _collection.DeleteOneAsync(IdFilter(id), ct);

  public async Task<int> CountActiveByRoleIdAsync(RoleId roleId, CancellationToken ct = default)
  {
    var roleBin = new BsonBinaryData(roleId.Value, GuidRepresentation.CSharpLegacy);
    var filter = Builders<User>.Filter.ElemMatch<BsonDocument>("projects",
      new BsonDocument { { "roleIds.roleId", roleBin }, { "isActive", true } });
    var count = await _collection.CountDocumentsAsync(filter, cancellationToken: ct);
    return (int)count;
  }

  public async Task<(IReadOnlyList<User> Items, int Total)> ListAsync(
    ProjectId? projectId,
    RoleId? roleId,
    bool? isActive,
    string? search,
    int page,
    int pageSize,
    IReadOnlyCollection<Guid>? allowedProjectIds = null,
    CancellationToken ct = default)
  {
    var builder = Builders<User>.Filter;
    var filters = new List<FilterDefinition<User>>();

    if (allowedProjectIds is not null)
    {
      var allowedBins = allowedProjectIds
        .Select(g => (BsonValue)new BsonBinaryData(g, GuidRepresentation.CSharpLegacy));
      filters.Add(builder.In("projects.projectId", allowedBins));
    }

    if (projectId is not null)
    {
      var projBin = new BsonBinaryData(projectId.Value, GuidRepresentation.CSharpLegacy);
      filters.Add(builder.Eq("projects.projectId", projBin));
    }
    if (roleId is not null)
    {
      var roleBin = new BsonBinaryData(roleId.Value, GuidRepresentation.CSharpLegacy);
      filters.Add(builder.Eq("projects.roleIds.roleId", roleBin));
    }
    if (isActive.HasValue)
    {
      filters.Add(builder.Eq("projects.isActive", isActive.Value));
    }
    if (!string.IsNullOrWhiteSpace(search))
    {
      var term = search.Trim();
      var pattern = System.Text.RegularExpressions.Regex.Escape(term);
      var regex = new MongoDB.Bson.BsonRegularExpression(pattern, "i");
      filters.Add(builder.Or(builder.Regex("projects.email", regex), builder.Regex("projects.displayName", regex)));
    }

    var combined = filters.Count > 0 ? builder.And(filters) : builder.Empty;

    var safePage = page < 1 ? 1 : page;
    var safeSize = pageSize < 1 ? 20 : (pageSize > 200 ? 200 : pageSize);

    var total = (int)await _collection.CountDocumentsAsync(combined, cancellationToken: ct);

    var items = await _collection
      .Find(combined)
      .SortByDescending(u => u.CreatedAt)
      .Skip((safePage - 1) * safeSize)
      .Limit(safeSize)
      .ToListAsync(ct);

    return (items, total);
  }
}
