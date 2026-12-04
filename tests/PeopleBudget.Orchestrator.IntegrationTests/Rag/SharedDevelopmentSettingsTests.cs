using Microsoft.Extensions.Configuration;
using PeopleBudget.Orchestrator.RAG.Api;

namespace PeopleBudget.Orchestrator.IntegrationTests.Rag;

/// <summary>
/// O host de RAG completa, em Development, as chaves vazias com o appsettings da API (RIC-275):
/// sem isso ele caia na subida pelo start-workflow-ai por falta de MongoDb:ConnectionString.
/// </summary>
public sealed class SharedDevelopmentSettingsTests : IDisposable
{
  private readonly string _apiSettings = Path.Combine(Path.GetTempPath(), $"api-{Guid.NewGuid():N}.json");

  public SharedDevelopmentSettingsTests()
    => File.WriteAllText(_apiSettings,
      """{"MongoDb":{"ConnectionString":"mongodb://api","DatabaseName":"workflow-ai"},"Jwt":{"Secret":"s","Issuer":"i","Audience":"a"}}""");

  public void Dispose() => File.Delete(_apiSettings);

  private static IConfiguration Config(Dictionary<string, string?> values)
    => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

  [Fact]
  public void ChaveVazia_VemDaApi()
  {
    var resolved = SharedDevelopmentSettings.Resolve(Config(new() { ["MongoDb:ConnectionString"] = "" }), _apiSettings);

    Assert.Equal("mongodb://api", resolved["MongoDb:ConnectionString"]);
    Assert.Equal("s", resolved["Jwt:Secret"]);
  }

  [Fact]
  public void ChaveJaConfigurada_NaoESobrescrita()
  {
    var resolved = SharedDevelopmentSettings.Resolve(
      Config(new() { ["MongoDb:ConnectionString"] = "mongodb://user-secrets" }), _apiSettings);

    Assert.False(resolved.ContainsKey("MongoDb:ConnectionString"));
  }

  [Fact]
  public void SemArquivoDaApi_NaoInventaNada()
    => Assert.Empty(SharedDevelopmentSettings.Resolve(Config(new()), Path.Combine(Path.GetTempPath(), "nao-existe.json")));
}
