using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.DependencyInjection;

/// <summary>
/// O modulo satisfaz as proprias dependencias de infraestrutura (RIC-253).
///
/// <para>Este teste existe porque o mesmo defeito aconteceu DUAS vezes. Primeiro com
/// <c>IDistributedCache</c>: registrado no Program.cs da API, ausente na CLI — que subia e
/// morria ao ativar o <c>RagChatClientFactory</c>. Depois com <c>IMemoryCache</c>: registrado
/// na API, ausente no Worker — e a primeira execucao apos o cache do RAG entrar falhou com
/// <c>No service for type IMemoryCache</c>.</para>
///
/// <para>Nos dois casos quem INTRODUZIU a dependencia foi o Infrastructure, e quem pagou foi
/// outro host. Registrar no host esconde o problema ate alguem subir um host novo — e o build
/// fica verde de qualquer jeito, porque falta de registro so aparece em execucao.</para>
/// </summary>
public class InfrastructureSelfSufficiencyTests
{
  private static ServiceProvider Montar()
  {
    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["MongoDb:ConnectionString"] = "mongodb://localhost:27017",
        ["MongoDb:DatabaseName"] = "teste"
      })
      .Build();

    var services = new ServiceCollection();
    services.AddLogging();
    services.AddInfrastructure(configuration);
    return services.BuildServiceProvider();
  }

  /// <summary>
  /// O cache em memoria que o <c>CachedRagRetriever</c> exige tem de vir do proprio modulo —
  /// senao a busca do RAG derruba qualquer host que nao seja a API.
  /// </summary>
  [Fact]
  public void CacheEmMemoria_VemDoProprioModulo()
  {
    using var provider = Montar();

    Assert.NotNull(provider.GetService<IMemoryCache>());
  }

  /// <summary>O caso anterior, que motivou o mesmo conserto para a CLI.</summary>
  [Fact]
  public void CacheDistribuido_VemDoProprioModulo()
  {
    using var provider = Montar();

    Assert.NotNull(provider.GetService<IDistributedCache>());
  }
}
