using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Mongo2Go;
using MongoDB.Driver;

namespace PeopleBudget.Orchestrator.IntegrationTests;

public class CustomWebApplicationFactory : CustomWebApplicationFactory<Program>
{
}

/// <summary>
/// Host de teste parametrizado pelo assembly da API alvo.
///
/// <para>Existem DUAS APIs desde que o RAG virou servico proprio: a do orquestrador e a
/// <c>RAG.Api</c>. Os controllers de conhecimento vivem na segunda, entao um teste que suba
/// o host errado recebe 404 e parece defeito de rota — quando o host e que nao tem aquele
/// controller.</para>
/// </summary>
/// <typeparam name="TEntryPoint">Ancora do assembly da API que o teste sobe.</typeparam>
public class CustomWebApplicationFactory<TEntryPoint> : WebApplicationFactory<TEntryPoint>, IAsyncLifetime
  where TEntryPoint : class
{
  private readonly string _testDatabaseName = $"orchestrator-tests-{Guid.NewGuid():N}";
  // mongod real self-contained: os testes de integracao nao dependem mais de um
  // MongoDB externo/user-secret; sobem um mongod efemero via Mongo2Go.
  private readonly MongoDbRunner _runner = MongoDbRunner.Start();
  private IMongoClient? _mongoClient;

  protected override void ConfigureWebHost(IWebHostBuilder builder)
  {
    builder.ConfigureAppConfiguration((_, config) =>
    {
      config.AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["Jwt:Secret"] = "integration-test-key-that-is-at-least-32-bytes-long!",
        ["MongoDb:ConnectionString"] = _runner.ConnectionString,
        ["MongoDb:DatabaseName"] = _testDatabaseName,
        ["Rag:BaseUrl"] = "http://127.0.0.1:1"
      });
    });

    builder.ConfigureServices((ctx, services) =>
    {
      var connectionString = ctx.Configuration["MongoDb:ConnectionString"]
        ?? _runner.ConnectionString;

      var mongoDescriptors = services
        .Where(d => d.ServiceType == typeof(IMongoClient) ||
                    d.ServiceType == typeof(IMongoDatabase))
        .ToList();

      foreach (var descriptor in mongoDescriptors)
        services.Remove(descriptor);

      _mongoClient = new MongoClient(connectionString);

      services.AddSingleton<IMongoClient>(_ => _mongoClient);
      services.AddScoped<IMongoDatabase>(sp =>
      {
        var client = sp.GetRequiredService<IMongoClient>();
        return client.GetDatabase(_testDatabaseName);
      });

      services.AddAuthentication(TestAuthHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
          TestAuthHandler.SchemeName, _ => { });

      services.PostConfigureAll<AuthenticationOptions>(o =>
      {
        o.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
        o.DefaultChallengeScheme = TestAuthHandler.SchemeName;
        o.DefaultScheme = TestAuthHandler.SchemeName;
      });
    });

    builder.UseEnvironment("Development");
  }

  public async Task InitializeAsync()
  {
    using var scope = Services.CreateScope();
    var projects = scope.ServiceProvider.GetRequiredService<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IProjectRepository>();
    await projects.AddAsync(TestAuthHandler.Project);
  }

  async Task IAsyncLifetime.DisposeAsync()
  {
    if (_mongoClient != null)
    {
      var db = _mongoClient.GetDatabase(_testDatabaseName);
      var collections = await (await db.ListCollectionNamesAsync()).ToListAsync();
      foreach (var name in collections)
        await db.DropCollectionAsync(name);
    }

    _runner.Dispose();
  }
}
