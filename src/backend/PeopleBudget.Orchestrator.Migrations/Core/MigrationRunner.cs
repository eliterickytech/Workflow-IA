using MongoDB.Bson;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public class MigrationRunner
{
  private readonly IMongoMigrationContext _context;
  private readonly IMongoCollection<BsonDocument> _migrationHistory;

  public MigrationRunner(IMongoMigrationContext context)
  {
    _context = context;
    _migrationHistory = context.Database.GetCollection<BsonDocument>("_migrations");
  }

  public async Task RunAsync(IEnumerable<IMigration> migrations, string? onlyVersion = null)
  {
    var all = migrations.ToList();
    EnsureUniqueVersions(all);
    EnsureAllMigrationsRegistered(all);
    if (onlyVersion is not null && !all.Any(m => m.Version == onlyVersion))
      throw new InvalidOperationException($"Migration '{onlyVersion}' nao registrada; nenhuma migration executada.");

    var applied = await GetAppliedVersionsAsync();

    var pending = all
      .Where(m => onlyVersion is null || m.Version == onlyVersion)
      .Where(m => !applied.Contains(m.Version))
      .OrderBy(m => System.Version.Parse(m.Version))
      .ToList();

    if (pending.Count == 0)
    {
      Console.WriteLine("[INFO] Nenhuma migração pendente.");
      return;
    }

    Console.WriteLine($"[INFO] {pending.Count} migração(ões) pendente(s).");

    foreach (var migration in pending)
    {
      Console.WriteLine($"[RUN]  {migration.Version} - {migration.Name}...");

      try
      {
        await migration.UpAsync(_context);
        await RecordMigrationAsync(migration);
        Console.WriteLine($"[OK]   {migration.Version} aplicada com sucesso.");
      }
      catch (Exception ex)
      {
        Console.WriteLine($"[FAIL] {migration.Version} falhou: {ex.Message}");
        throw;
      }
    }

    Console.WriteLine($"[INFO] Todas as migrações aplicadas com sucesso.");
  }

  /// <summary>
  /// Versao e a IDENTIDADE da migration no historico: duas com o mesmo numero fazem a
  /// segunda ser considerada aplicada assim que a primeira roda, e ela nunca executa —
  /// silenciosamente, para sempre. Falhar aqui e a unica forma de isso aparecer.
  /// </summary>
  private static void EnsureUniqueVersions(IReadOnlyList<IMigration> migrations)
  {
    var duplicated = migrations
      .GroupBy(m => m.Version)
      .Where(group => group.Count() > 1)
      .Select(group => $"{group.Key}: {string.Join(", ", group.Select(m => m.GetType().Name))}")
      .ToList();

    if (duplicated.Count == 0) return;

    throw new InvalidOperationException(
      "Migrations com a MESMA versao — a segunda de cada par nunca rodaria: "
      + string.Join(" | ", duplicated)
      + ". Renumere para a proxima versao livre antes de rodar.");
  }

  /// <summary>
  /// Migration que existe no assembly mas nao foi registrada no array do Program NUNCA
  /// roda, e nada acusa: o arquivo esta la, parece entregue, e o efeito no dado nunca
  /// acontece. Foi assim que a M064 de estimation_rules ficou de fora (RIC-221).
  /// </summary>
  private static void EnsureAllMigrationsRegistered(IReadOnlyList<IMigration> migrations)
  {
    var registered = migrations.Select(m => m.GetType()).ToHashSet();

    var missing = typeof(MigrationRunner).Assembly
      .GetTypes()
      .Where(type => typeof(IMigration).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface)
      .Where(type => !registered.Contains(type))
      .Select(type => type.Name)
      .OrderBy(name => name)
      .ToList();

    if (missing.Count == 0) return;

    throw new InvalidOperationException(
      "Migrations existem no projeto mas NAO estao registradas no Program e por isso nunca rodam: "
      + string.Join(", ", missing)
      + ". Registre no array, ou remova o arquivo se estiver obsoleto.");
  }

  public async Task RollbackAsync(IMigration migration)
  {
    var applied = await GetAppliedVersionsAsync();
    if (!applied.Contains(migration.Version))
    {
      Console.WriteLine($"[SKIP] {migration.Version} não está aplicada.");
      return;
    }

    Console.WriteLine($"[DOWN] {migration.Version} - {migration.Name}...");
    await migration.DownAsync(_context);

    var filter = Builders<BsonDocument>.Filter.Eq("version", migration.Version);
    await _migrationHistory.DeleteOneAsync(filter);
    Console.WriteLine($"[OK]   {migration.Version} revertida.");
  }

  public async Task MarkAppliedAsync(IMigration migration)
  {
    var applied = await GetAppliedVersionsAsync();
    if (applied.Contains(migration.Version))
    {
      Console.WriteLine($"[SKIP] {migration.Version} já está marcada como aplicada.");
      return;
    }

    Console.WriteLine($"[MARK] {migration.Version} - {migration.Name} (sem executar UpAsync)...");
    await RecordMigrationAsync(migration);
    Console.WriteLine($"[OK]   {migration.Version} marcada como aplicada.");
  }

  public async Task<List<string>> GetAppliedVersionsAsync()
  {
    var docs = await _migrationHistory.Find(FilterDefinition<BsonDocument>.Empty)
      .Project(Builders<BsonDocument>.Projection.Include("version"))
      .ToListAsync();

    return docs.Select(d => d["version"].AsString).ToList();
  }

  private async Task RecordMigrationAsync(IMigration migration)
  {
    var doc = new BsonDocument
    {
      { "version", migration.Version },
      { "name", migration.Name },
      { "appliedAt", DateTime.UtcNow }
    };
    await _migrationHistory.InsertOneAsync(doc);
  }
}
