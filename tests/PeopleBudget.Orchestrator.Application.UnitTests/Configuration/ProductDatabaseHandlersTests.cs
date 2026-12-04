using PeopleBudget.Orchestrator.Application.Commands.Configuration;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Interfaces.Security;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Domain.Aggregates.Configuration;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Configuration;

/// <summary>
/// Cadastro dos bancos do produto por ambiente: a credencial entra cifrada e nunca volta, e cada
/// ambiente ganha o seu servidor MCP no projeto.
/// </summary>
public class ProductDatabaseHandlersTests
{
  private const string Connection = "mongodb+srv://leitor:segredo@cluster0.abc.mongodb.net/?retryWrites=true";

  private readonly Guid _projectId = Guid.NewGuid();
  private readonly Guid _actor = Guid.NewGuid();
  private readonly IProjectSettingsRepository _settings = Substitute.For<IProjectSettingsRepository>();
  private readonly IMcpServerRepository _servers = Substitute.For<IMcpServerRepository>();
  private readonly ISecretProtector _secrets = Substitute.For<ISecretProtector>();
  private readonly IProductDatabaseEnvironments _environments = Substitute.For<IProductDatabaseEnvironments>();
  private readonly List<McpServer> _catalog = [];
  private List<ProductDatabaseEnvironment> _stored = [];

  public ProductDatabaseHandlersTests()
  {
    _secrets.Protect(Arg.Any<string>()).Returns(ci => "cifrado:" + ci.Arg<string>().Length);
    _settings.GetByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(_ => new ProjectSettings { ProjectId = _projectId, ProductDatabases = _stored.ToList() });
    _settings.UpsertProductDatabasesAsync(_projectId, Arg.Do<IReadOnlyList<ProductDatabaseEnvironment>>(e => _stored = e.ToList()), Arg.Any<CancellationToken>())
      .Returns(Task.CompletedTask);
    _servers.GetAllAsync(Arg.Any<CancellationToken>()).Returns(_ => _catalog.ToList());
    _servers.AddAsync(Arg.Do<McpServer>(_catalog.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
  }

  private ProductDatabaseHandlers Handlers() => new(_settings, _servers, _secrets, _environments);

  private Task<ProductDatabaseEnvironmentDto> Save(string env, string? connection, bool active = true)
    => Handlers().Handle(
      new UpsertProductDatabaseCommand(new UpsertProductDatabaseRequest(env, null, connection, null, active), _actor, _projectId),
      CancellationToken.None);

  [Fact]
  public async Task NovoAmbiente_GravaCredencialCifradaEDevolveSoOHost()
  {
    var dto = await Save("PROD", Connection);

    var stored = Assert.Single(_stored);
    Assert.Equal("prod", stored.Environment);
    Assert.StartsWith("cifrado:", stored.ConnectionStringEncrypted);
    Assert.Equal("peoplebudget", stored.ControlDatabase);
    Assert.True(dto.ConnectionConfigured);
    Assert.Equal("cluster0.abc.mongodb.net", dto.ConnectionHost);
    Assert.DoesNotContain("segredo", System.Text.Json.JsonSerializer.Serialize(dto));
  }

  [Fact]
  public async Task NovoAmbiente_CriaOServidorMcpDoProjetoComAsToolsDeLeitura()
  {
    await Save("prod", Connection);

    var server = Assert.Single(_catalog);
    Assert.Equal("mongodb-prod", server.Name);
    Assert.Equal(_projectId, server.ProjectId);
    Assert.Equal(INativeMcpToolHost.NativeMarker, server.Command);
    Assert.Equal("prod", server.Environment[ProductDatabaseTools.EnvironmentVariable]);
    Assert.Equal(EMcpServerCategory.ProjectSpecialist, server.Category);
    Assert.True(server.IsActive);
    Assert.Equal(
      ProductDatabaseTools.PerEnvironment.Select(t => t.Name).OrderBy(n => n),
      server.Tools.Select(t => t.Name).OrderBy(n => n));
  }

  [Fact]
  public async Task NovoAmbiente_SemConnectionString_EhRecusado()
    => await Assert.ThrowsAsync<DomainException>(() => Save("dev", null));

  [Fact]
  public async Task ConnectionStringQueNaoEhMongo_EhRecusada()
    => await Assert.ThrowsAsync<DomainException>(() => Save("dev", "Server=sql;User=sa"));

  [Fact]
  public async Task AlterarSemConnectionString_MantemACredencialEReusaOServidor()
  {
    await Save("dev", Connection);
    var cifrada = _stored[0].ConnectionStringEncrypted;

    await Save("dev", connection: null, active: false);

    Assert.Equal(cifrada, Assert.Single(_stored).ConnectionStringEncrypted);
    var server = Assert.Single(_catalog);
    Assert.False(server.IsActive);
    await _servers.Received(1).UpdateAsync(server, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task UmServidorPorAmbiente()
  {
    await Save("dev", Connection);
    await Save("prod", Connection);

    Assert.Equal(["mongodb-dev", "mongodb-prod"], _catalog.Select(s => s.Name).OrderBy(n => n));
    Assert.Equal(2, _stored.Count);
  }

  [Fact]
  public async Task ApagarAmbiente_TiraDoCadastroEDesativaOServidor()
  {
    await Save("prod", Connection);

    await Handlers().Handle(new DeleteProductDatabaseCommand("prod", _actor, _projectId), CancellationToken.None);

    Assert.Empty(_stored);
    Assert.False(Assert.Single(_catalog).IsActive);
  }

  [Fact]
  public async Task Listar_NaoTrazACredencial()
  {
    await Save("prod", Connection);

    var list = await Handlers().Handle(new GetProductDatabasesQuery(_projectId), CancellationToken.None);

    var item = Assert.Single(list);
    Assert.True(item.ConnectionConfigured);
    Assert.Equal("mongodb-prod", item.McpServerName);
    Assert.DoesNotContain("cifrado", System.Text.Json.JsonSerializer.Serialize(list));
  }
}
