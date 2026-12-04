using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Infrastructure.Persistence;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;

// MongoWarmupHostedService dispara um ping em background (fire-and-forget). Cobrimos
// que Start/Stop nao bloqueiam nem lancam mesmo com o client mockado (o ping em
// background e best-effort e qualquer falha e apenas logada).
public class MongoWarmupHostedServiceTests
{
  private static MongoWarmupHostedService Sut()
  {
    var client = Substitute.For<IMongoClient>();
    client.GetDatabase(Arg.Any<string>(), Arg.Any<MongoDatabaseSettings>())
      .Returns(Substitute.For<IMongoDatabase>());

    return new MongoWarmupHostedService(
      client,
      Options.Create(new MongoSettings { DatabaseName = "db", ConnectionString = "mongodb://x" }),
      Substitute.For<ILogger<MongoWarmupHostedService>>());
  }

  [Fact]
  public async Task StartAsync_CompletesWithoutBlocking()
  {
    await Sut().StartAsync(CancellationToken.None);
  }

  [Fact]
  public async Task StopAsync_CompletesWithoutThrowing()
  {
    await Sut().StopAsync(CancellationToken.None);
  }
}
