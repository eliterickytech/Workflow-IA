using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PeopleBudget.Orchestrator.API.Health;
using PeopleBudget.Orchestrator.API.Middleware;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.IntegrationTests.Health;

public class CatalogSyncHealthCheckTests
{
  [Theory]
  [InlineData(true, "Healthy")]
  [InlineData(false, "Degraded")]
  public async Task HealthEndpointDoesNotInspectCatalogsOrNeedAMongoConnection(bool available, string expected)
  {
    var root = Directory.CreateTempSubdirectory("catalog-health-").FullName;
    if (available) Directory.CreateDirectory(Path.Combine(root, ".ai"));
    try
    {
      var resolver = Substitute.For<IRepoRootResolver>();
      resolver.Resolve().Returns(available ? root : null);
      var catalog = Substitute.For<ICatalogSyncService>();
      catalog.GetStatusAsync(Arg.Any<CatalogSyncScope>(), Arg.Any<CancellationToken>())
        .Returns(Task.FromException<CatalogSyncStatus>(new OperationCanceledException("Varredura pesada nao deve ser chamada")));
      using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
      {
        services.AddLogging();
        services.AddSingleton(resolver);
        services.AddSingleton(catalog);
        services.AddHealthChecks().AddCheck<CatalogSyncHealthCheck>("catalog-sync");
      }).Configure(app =>
      {
        app.UseMiddleware<GlobalExceptionHandler>();
        app.UseHealthChecks("/health");
      }));
      using var client = server.CreateClient();
      using var response = await client.GetAsync("/health");
      Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      Assert.Equal(expected, await response.Content.ReadAsStringAsync());
      await catalog.DidNotReceiveWithAnyArgs().GetStatusAsync(default!, default);
    }
    finally
    {
      if (available) Directory.Delete(Path.Combine(root, ".ai"));
      Directory.Delete(root);
    }
  }
}
