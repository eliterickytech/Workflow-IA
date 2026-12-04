using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.Migrations.Core;

public interface IMongoMigrationContext
{
  IMongoDatabase Database { get; }
  IConfiguration Configuration { get; }
}

public class MongoMigrationContext : IMongoMigrationContext
{
  public IMongoDatabase Database { get; }
  public IConfiguration Configuration { get; }

  public MongoMigrationContext(IMongoDatabase database, IConfiguration configuration)
  {
    Database = database;
    Configuration = configuration;
  }
}
