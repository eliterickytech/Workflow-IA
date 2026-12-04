namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

public class MongoSettings
{
  public const string SectionName = "MongoDb";

  public string ConnectionString { get; set; } = default!;
  public string DatabaseName { get; set; } = default!;
}
