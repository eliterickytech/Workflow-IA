using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// O AGENTS.md voltou ao banco, mas POR PROJETO e so por acao da pessoa (RIC-280). Substitui o
/// teste da RIC-264 que proibia qualquer processo de bootstrap: a proibicao existia porque o
/// documento era unico e global e a subida da API o reescrevia. As duas garantias que importam
/// continuam aqui: a familia e o processo existem (para a sincronizacao materializar) e NENHUM
/// servico de fundo depende do servico de bootstrap (para nada renderizar ou gravar sozinho).
/// </summary>
public class BootstrapDocumentsPerProjectTests
{
  private static ServiceCollection Composed()
  {
    var services = new ServiceCollection();
    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        ["MongoDb:ConnectionString"] = "mongodb://localhost:27017",
        ["MongoDb:DatabaseName"] = "test"
      })
      .Build();

    services.AddInfrastructure(configuration);
    return services;
  }

  [Fact]
  public void SincronizacaoDoAmbiente_TemOProcessoDeBootstrapAntesDoPerfilGlobal()
  {
    var keys = EnvironmentSyncCatalog.Definitions.Select(d => d.Key).ToList();

    var bootstrap = keys.IndexOf(EnvironmentSyncCatalog.Bootstrap);
    var installation = keys.IndexOf(EnvironmentSyncCatalog.McpConfig);

    Assert.True(bootstrap >= 0, "processo 'bootstrap' ausente do catalogo da Sincronizacao do Ambiente");
    Assert.True(bootstrap < installation, "o AGENTS.md precisa ser gravado antes da instalacao do perfil global");
  }

  [Fact]
  public void FamiliaERunnerDeBootstrap_EstaoRegistrados()
  {
    var services = Composed();

    Assert.Contains(services, d => d.ServiceType == typeof(ICatalogSyncFamily)
      && d.ImplementationType == typeof(BootstrapDocumentSyncFamily));
    Assert.Contains(services, d => d.ServiceType == typeof(ISyncProcessRunner)
      && d.ImplementationType == typeof(BootstrapMaterializeRunner));
    Assert.Contains(services, d => d.ServiceType == typeof(IBootstrapDocumentService));
  }

  /// <summary>Servico de fundo que dependesse do servico de bootstrap ou da leitura do arquivo
  /// local seria a assinatura de "renderiza ou confere sozinho". Tudo aqui e por acao: login,
  /// cadastro no Portal ou Sincronizacao do Ambiente.</summary>
  [Fact]
  public void NenhumHostedService_DependeDoBootstrap()
  {
    var culpados = Composed()
      .Where(d => d.ServiceType == typeof(IHostedService))
      .Select(d => d.ImplementationType)
      .Where(t => t is not null)
      .Where(t => t!.GetConstructors()
        .SelectMany(c => c.GetParameters())
        .Any(p => p.ParameterType == typeof(IBootstrapDocumentService)
          || p.ParameterType == typeof(IBootstrapLocalFile)))
      .Select(t => t!.Name)
      .ToList();

    Assert.True(culpados.Count == 0,
      "Servico de fundo nao pode renderizar nem conferir o AGENTS.md sozinho (RIC-280): " + string.Join(", ", culpados));
  }

  [Fact]
  public void FamiliaBootstrap_TemDefaultDbToFile()
  {
    Assert.True(CatalogFamilyDefaults.TryGet(BootstrapDocumentSyncFamily.FamilyName, out var defaults));
    Assert.Equal(Domain.Enums.ESyncDirection.DbToFile, defaults.Direction);
  }
}
