using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// Subir a aplicacao nao pode ESCREVER em disco (RIC-264).
///
/// <para>Ate aqui o <c>CatalogSyncBootHostedService</c> rodava um <c>Apply</c> nas duas
/// direcoes a cada boot, com escopo de sistema e usuario vazio: sem dono, sem projeto,
/// sobre o catalogo inteiro. Em 16/09/2026 isso reescreveu o <c>AGENTS.md</c> a partir de
/// uma versao antiga do banco e apagou tres secoes recem-commitadas — inclusive a regra
/// que manda editar o BANCO em vez do arquivo, que foi vitima de si mesma. Nenhum erro,
/// nenhum log de alerta: o arquivo simplesmente amanheceu diferente.</para>
///
/// <para>O teste olha os REGISTROS de <see cref="IHostedService"/>, nao um nome de classe.
/// Recriar o servico com outro nome falha aqui do mesmo jeito — que e o ponto: o defeito
/// nao era o nome, era sincronizar sem ninguem pedir.</para>
/// </summary>
public class NoAutomaticSyncOnBootTests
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

  /// <summary>Nenhum servico de fundo pode depender do sincronizador: e a assinatura de
  /// "sincroniza sozinho". A verificacao e por TIPO registrado, entao vale para qualquer
  /// classe futura que tente o mesmo.</summary>
  [Fact]
  public void NenhumHostedService_DependeDoSincronizador()
  {
    var hosted = Composed()
      .Where(d => d.ServiceType == typeof(IHostedService))
      .Select(d => d.ImplementationType)
      .Where(t => t is not null)
      .ToList();

    Assert.True(
      hosted.Count > 0,
      "A composicao nao registrou servico de fundo NENHUM. O teste abaixo passaria por "
      + "lista vazia, sem verificar nada — que e pior do que nao existir.");

    var culpados = hosted
      .Where(t => t!.GetConstructors()
        .SelectMany(c => c.GetParameters())
        .Any(p => p.ParameterType == typeof(ICatalogSyncService)))
      .Select(t => t!.Name)
      .ToList();

    Assert.True(
      culpados.Count == 0,
      "Servico de fundo nao pode sincronizar: sincronizar ESCREVE em disco, e escrita "
      + "que ninguem pediu ja apagou secao inteira do AGENTS.md sem erro nenhum (RIC-264). "
      + "Sincronizacao so por acao explicita no Portal. Culpado(s): "
      + string.Join(", ", culpados));
  }

  /// <summary>O servico que fazia isso nao pode voltar pelo nome antigo. Complementa o
  /// teste acima, que cobre o caso geral: este da a mensagem certa para quem reintroduzir
  /// exatamente a classe removida — por exemplo restaurando um arquivo de um commit velho.</summary>
  [Fact]
  public void ServicoDeSyncNoBoot_NaoFoiReintroduzido()
  {
    var infraestrutura = typeof(PeopleBudget.Orchestrator.Infrastructure.CatalogSync.CatalogSyncService).Assembly;
    var reintroduzido = infraestrutura
      .GetTypes()
      .Where(t => typeof(IHostedService).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
      .Select(t => t.Name)
      .Where(n => n.Contains("CatalogSync", StringComparison.OrdinalIgnoreCase))
      .ToList();

    Assert.True(
      reintroduzido.Count == 0,
      "O sincronizador de boot voltou como servico de fundo: " + string.Join(", ", reintroduzido)
      + ". A sincronizacao e disparada pelo Portal (menu Configuracoes > Sincronizacao de "
      + "catalogos), no escopo do usuario e do projeto dele.");
  }
}
