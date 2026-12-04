namespace PeopleBudget.Orchestrator.Migrations.Core;

public interface IMigration
{
  string Version { get; }
  string Name { get; }
  Task UpAsync(IMongoMigrationContext context);
  Task DownAsync(IMongoMigrationContext context);
}
