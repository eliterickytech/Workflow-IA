using System.Text.Json;
using MongoDB.Bson;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;
using PeopleBudget.Orchestrator.Infrastructure.Tools;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// Um servidor MCP por ambiente: a mesma tool de leitura, chamada por <c>mongodb-prod</c>, le o
/// banco de producao do projeto com a credencial do cadastro e so aceita tenant mapeado. Chamada
/// pelo servidor proprio, segue como sempre.
/// </summary>
public class ProductDatabaseEnvironmentToolSetTests
{
  private static readonly Guid ProjectId = Guid.NewGuid();

  private static readonly ProductDatabaseTenant Acme = new("ACME Industria SA", "ACME", "tenantacme01", true);
  private static readonly ProductDatabaseTenant Beta = new("Beta Servicos Ltda", "BETA", "tenantbeta02", true);
  private static readonly ProductDatabaseTenant Antigo = new("Cliente Antigo", null, "tenantold03", false);

  private readonly IProductDatabaseReadService _legacy = Substitute.For<IProductDatabaseReadService>();
  private readonly IProductDatabaseReadService _prodReader = Substitute.For<IProductDatabaseReadService>();
  private readonly IProductDatabaseEnvironments _environments = Substitute.For<IProductDatabaseEnvironments>();
  private readonly NativeMcpInvocationContext _context = new();

  public ProductDatabaseEnvironmentToolSetTests()
  {
    _environments.OpenAsync(ProjectId, "prod", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseSession("prod", _prodReader, [Acme, Beta, Antigo]));
    _prodReader.CountAsync(default!, default, default, default).ReturnsForAnyArgs(ci =>
      new ProductDatabaseCountResult(ci.ArgAt<string>(0), 42, new ProductDatabaseQuery(ci.ArgAt<string?>(1)!, "count", ci.ArgAt<string>(0))));
  }

  private ProductDatabaseReadMcpToolSet ToolSet() => new(_legacy, _context, _environments);

  private void CalledThrough(string environment)
    => _context.Server = new NativeMcpServerContext(
      $"mongodb-{environment}", ProjectId,
      new Dictionary<string, string> { [ProductDatabaseTools.EnvironmentVariable] = environment });

  [Fact]
  public async Task ServidorDoAmbiente_LeOBancoDoAmbienteNoTenantPeloNomeDoCliente()
  {
    CalledThrough("prod");

    var json = await ToolSet().InvokeAsync(ProductDatabaseTools.Count, new Dictionary<string, object>
    {
      ["collection"] = "Employee",
      ["tenant"] = "acme industria sa",
    });

    await _prodReader.Received(1).CountAsync("Employee", "tenantacme01", null, Arg.Any<CancellationToken>());
    await _legacy.DidNotReceiveWithAnyArgs().CountAsync(default!, default, default, default);
    using var document = JsonDocument.Parse(json);
    Assert.Equal("prod", document.RootElement.GetProperty("environment").GetString());
    Assert.Equal("ACME Industria SA", document.RootElement.GetProperty("tenant").GetString());
    Assert.Equal(42, document.RootElement.GetProperty("count").GetInt64());
  }

  [Fact]
  public async Task ServidorDoAmbiente_SemTenant_PedeOTenantEmVezDeChutar()
  {
    CalledThrough("prod");

    var ex = await Assert.ThrowsAsync<ArgumentException>(() => ToolSet().InvokeAsync(
      ProductDatabaseTools.Count, new Dictionary<string, object> { ["collection"] = "Employee" }));

    Assert.Contains(ProductDatabaseTools.ListTenants, ex.Message);
  }

  [Fact]
  public async Task ServidorDoAmbiente_TenantForaDoMapeamento_EhRecusado()
  {
    CalledThrough("prod");

    await Assert.ThrowsAsync<ArgumentException>(() => ToolSet().InvokeAsync(
      ProductDatabaseTools.Count,
      new Dictionary<string, object> { ["collection"] = "Employee", ["tenant"] = "tenant-de-outro-cluster" }));
    await _prodReader.DidNotReceiveWithAnyArgs().CountAsync(default!, default, default, default);
  }

  /// <summary>O dataload grava erro e retorno no banco de controle (IntegrationError,
  /// HRPlatformIntegrationError): a leitura do ambiente precisa alcanca-lo pelo nome.</summary>
  [Theory]
  [InlineData("peoplebudget")]
  [InlineData("PeopleBudget")]
  public async Task ServidorDoAmbiente_LeOBancoDeControle(string value)
  {
    _environments.OpenAsync(ProjectId, "prod", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseSession("prod", _prodReader, [Acme, Beta], "peoplebudget"));
    CalledThrough("prod");

    var json = await ToolSet().InvokeAsync(ProductDatabaseTools.Count, new Dictionary<string, object>
    {
      ["collection"] = "HRPlatformIntegrationError",
      ["tenant"] = value,
    });

    await _prodReader.Received(1).CountAsync("HRPlatformIntegrationError", "peoplebudget", null, Arg.Any<CancellationToken>());
    using var document = JsonDocument.Parse(json);
    Assert.Equal("(banco de controle peoplebudget)", document.RootElement.GetProperty("tenant").GetString());
  }

  /// <summary>Scripts de banco (que podem gravar) resolvem o alvo por ResolveTenant: o banco de
  /// controle nunca sai dali.</summary>
  [Fact]
  public void ResolveTenant_NuncaDevolveOBancoDeControle()
  {
    var session = new ProductDatabaseSession("prod", _prodReader, [Acme, Beta], "peoplebudget");

    Assert.True(session.IsControlDatabase("peoplebudget"));
    Assert.Throws<ArgumentException>(() => session.ResolveTenant("peoplebudget"));
  }

  [Fact]
  public async Task ListTenants_InformaOBancoDeControle()
  {
    _environments.OpenAsync(ProjectId, "prod", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseSession("prod", _prodReader, [Acme], "peoplebudget"));
    CalledThrough("prod");

    var json = await ToolSet().InvokeAsync(ProductDatabaseTools.ListTenants, new Dictionary<string, object>());

    using var document = JsonDocument.Parse(json);
    Assert.Equal("peoplebudget", document.RootElement.GetProperty("controlDatabase").GetString());
  }

  [Fact]
  public async Task ListTenants_TrazSoOsAtivosPorPadraoEFiltraPelaBusca()
  {
    CalledThrough("prod");

    var json = await ToolSet().InvokeAsync(ProductDatabaseTools.ListTenants, new Dictionary<string, object> { ["search"] = "a" });

    using var document = JsonDocument.Parse(json);
    var databases = document.RootElement.GetProperty("tenants").EnumerateArray()
      .Select(t => t.GetProperty("database").GetString()).ToList();
    Assert.Equal(["tenantacme01", "tenantbeta02"], databases);
  }

  [Fact]
  public async Task ServidorProprio_SegueNoLeitorDeSempre()
  {
    _legacy.CountAsync(default!, default, default, default).ReturnsForAnyArgs(
      new ProductDatabaseCountResult("Employee", 7, new ProductDatabaseQuery("tenantdev", "count", "Employee")));

    await ToolSet().InvokeAsync(ProductDatabaseTools.Count, new Dictionary<string, object> { ["collection"] = "Employee" });

    await _legacy.Received(1).CountAsync("Employee", null, null, Arg.Any<CancellationToken>());
    await _environments.DidNotReceiveWithAnyArgs().OpenAsync(default, default!, default);
  }

  [Fact]
  public async Task ServidorProprio_NaoListaTenants()
    => await Assert.ThrowsAsync<ArgumentException>(() =>
      ToolSet().InvokeAsync(ProductDatabaseTools.ListTenants, new Dictionary<string, object>()));

  [Fact]
  public void ResolveTenant_NomeParcialAmbiguo_PedeODatabase()
  {
    var session = new ProductDatabaseSession("prod", _prodReader, [Acme, Beta]);

    var ex = Assert.Throws<ArgumentException>(() => session.ResolveTenant("a"));

    Assert.Contains("mais de um tenant", ex.Message);
  }

  [Theory]
  [InlineData("tenantbeta02")]
  [InlineData("BETA")]
  [InlineData("Servicos")]
  public void ResolveTenant_AceitaDatabaseNomeCurtoOuTrechoUnico(string value)
    => Assert.Equal("tenantbeta02", new ProductDatabaseSession("prod", _prodReader, [Acme, Beta]).ResolveTenant(value).Database);

  [Fact]
  public void TenantInformation_ViraNomeDoClienteEDatabase()
  {
    var tenant = ProductDatabaseEnvironments.ToTenant(new BsonDocument
    {
      { "DataBaseName", "tenantacme01" },
      { "IsActive", false },
      { "RACAuthInformation", new BsonDocument { { "Name", " ACME Industria SA " }, { "SmallName", "ACME" } } },
    });

    Assert.Equal(new ProductDatabaseTenant("ACME Industria SA", "ACME", "tenantacme01", false), tenant);
  }

  [Fact]
  public void TenantInformation_SemDatabase_EhIgnorado()
    => Assert.Null(ProductDatabaseEnvironments.ToTenant(new BsonDocument { { "IsActive", true } }));

  /// <summary>Ativar o servidor de banco no Portal descobre so as tools de banco; o proprio nao
  /// recebe a lista de tenants, que so existe por ambiente.</summary>
  [Fact]
  public async Task Descoberta_SeparaAsToolsDeCadaServidorNativo()
  {
    var host = new NativeOrchestratorMcpToolHost(
      [new JiraMcpToolSet(new JiraTools(Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.Integrations.IJiraIssueService>())), ToolSet(),
       new DbScriptMcpToolSet(Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.DbScripts.IDbScriptService>(),
         Substitute.For<PeopleBudget.Orchestrator.Application.Interfaces.ICurrentUserService>())]);
    var servers = Substitute.For<PeopleBudget.Orchestrator.Domain.Interfaces.Repositories.IMcpServerRepository>();
    servers.GetByNameAsync("mongodb-prod", Arg.Any<CancellationToken>()).Returns(
      PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer.Create("mongodb-prod", "stdio", "{ORCHESTRATOR_NATIVE}",
        environment: new Dictionary<string, string> { [ProductDatabaseTools.EnvironmentVariable] = "prod" }));
    servers.GetByNameAsync("orchestrator", Arg.Any<CancellationToken>()).Returns(
      PeopleBudget.Orchestrator.Domain.Aggregates.McpServer.McpServer.Create("orchestrator", "stdio", "{ORCHESTRATOR_NATIVE}"));
    var discovery = new PeopleBudget.Orchestrator.Infrastructure.Mcp.Catalog.McpToolDiscovery(null!, host, servers);

    var prod = (await discovery.DiscoverAsync("mongodb-prod")).Select(t => t.Name).OrderBy(n => n).ToList();
    var own = (await discovery.DiscoverAsync("orchestrator")).Select(t => t.Name).ToList();

    Assert.Equal(ProductDatabaseTools.PerEnvironment.Select(t => t.Name).OrderBy(n => n), prod);
    Assert.Contains("jira_download_attachments", own);
    Assert.DoesNotContain(ProductDatabaseTools.ListTenants, own);
    Assert.DoesNotContain(DbScriptTools.Run, own);
  }

  [Theory]
  [InlineData("""[{"$match":{"$where":"sleep(100000)"}}]""")]
  [InlineData("""[{"$match":{"$expr":{"$function":{"body":"function(){}","args":[],"lang":"js"}}}}]""")]
  [InlineData("""[{"$lookup":{"from":"Employer","pipeline":[{"$merge":{"into":"Copia"}}],"as":"e"}}]""")]
  [InlineData("""[{"$facet":{"a":[{"$out":"Copia"}]}}]""")]
  public void Agregacao_OperadorProibidoAninhado_EhRecusado(string pipeline)
  {
    var verdict = AggregationStageGuard.Inspect(pipeline);

    Assert.False(verdict.Allowed);
    Assert.Contains("leitura", verdict.RejectionReason);
  }

  /// <summary>Um <c>$limit</c> antes de <c>$unwind</c> nao limita o que sai: o teto entra no fim.</summary>
  [Fact]
  public void Agregacao_LimitQueNaoEhOUltimo_GanhaOTetoNoFim()
  {
    var stages = AggregationStageGuard.Inspect("""[{"$limit":5},{"$unwind":"$itens"}]""").Stages!;

    Assert.Equal(AggregationStageGuard.MaximumLimit, stages[^1]["$limit"].AsInt32);
  }
}
