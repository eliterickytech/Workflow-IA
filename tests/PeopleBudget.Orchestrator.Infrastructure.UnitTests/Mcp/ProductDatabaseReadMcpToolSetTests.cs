using System.Text.Json;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Infrastructure.Tools;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

/// <summary>
/// RIC-229: leitura da base do produto. Duas garantias que nao podem regredir — a
/// lista fechada de databases (o cluster hospeda 27 tenants) e o eco da consulta
/// executada, que alimenta o "Veja a consulta" na tela.
/// </summary>
public class ProductDatabaseReadMcpToolSetTests
{
  private const string DevTenant = "tenant0159a3f6aec1457ca9700341d88ce49a";

  private readonly IProductDatabaseReadService _productRead = Substitute.For<IProductDatabaseReadService>();

  private ProductDatabaseReadMcpToolSet CreateToolSet() => new(_productRead);

  private static ProductDatabaseReadService CreateService()
    => new(Substitute.For<IMongoClient>());

  [Fact]
  public void AllowedDatabases_ContainsOnlyTheDevelopmentTenant()
  {
    var service = CreateService();

    var allowed = Assert.Single(service.AllowedDatabases);
    Assert.Equal(DevTenant, allowed);
    Assert.Equal(DevTenant, service.DefaultDatabase);
  }

  [Theory]
  [InlineData("tenant23599a1481a3439c8af5625511a9b93f")]
  [InlineData("workflow-ai")]
  [InlineData("admin")]
  public async Task Count_WithDatabaseOutsideWhitelist_IsRejectedBeforeConnecting(string database)
  {
    var service = CreateService();

    var error = await Assert.ThrowsAsync<ArgumentException>(
      () => service.CountAsync("Employer", database));

    Assert.Contains(database, error.Message);
    Assert.Contains(DevTenant, error.Message);
  }

  [Fact]
  public async Task ListCollections_WithDatabaseOutsideWhitelist_IsRejected()
  {
    var service = CreateService();

    await Assert.ThrowsAsync<ArgumentException>(() => service.ListCollectionsAsync("outro-tenant"));
  }

  [Fact]
  public async Task Find_WithoutCollection_IsRejected()
  {
    var service = CreateService();

    await Assert.ThrowsAsync<ArgumentException>(() => service.FindAsync(string.Empty));
  }

  [Theory]
  [InlineData("count", "Employer", "{\"Active\":true}", null, null, null, "db.Employer.countDocuments({\"Active\":true})")]
  [InlineData("count", "Employer", null, null, null, null, "db.Employer.countDocuments({})")]
  [InlineData("find", "CompanyGroup", "{\"Active\":true}", null, null, 5, "db.CompanyGroup.find({\"Active\":true}).limit(5)")]
  [InlineData("list_collections", null, null, null, null, null, "db.getCollectionNames()")]
  public void ToMongoShell_RendersCopyableQuery(
    string operation, string? collection, string? filter, string? projection, string? sort, int? limit, string expected)
  {
    var query = new ProductDatabaseQuery(DevTenant, operation, collection, filter, projection, sort, limit);

    Assert.Equal(expected, query.ToMongoShell());
  }

  /// <summary>RIC-229: sem `sort` no render, a consulta exibida diferia da executada —
  /// o usuario pediu "as ultimas 10" e via uma query sem ordenacao nenhuma.</summary>
  [Fact]
  public void ToMongoShell_IncludesSortProjectionAndLimit()
  {
    var query = new ProductDatabaseQuery(
      DevTenant, "find", "SimulationPlanning", "{\"Active\":true}",
      "{\"Name\":1,\"Status\":1}", "{\"DateCreated\":-1}", 10);

    Assert.Equal(
      "db.SimulationPlanning.find({\"Active\":true}, {\"Name\":1,\"Status\":1}).sort({\"DateCreated\":-1}).limit(10)",
      query.ToMongoShell());
  }

  [Fact]
  public async Task Count_Output_CarriesTheExecutedQueryForTheModal()
  {
    _productRead
      .CountAsync("Employer", null, "{\"Active\":true}", Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseCountResult(
        "Employer",
        19,
        new ProductDatabaseQuery(DevTenant, "count", "Employer", "{\"Active\":true}")));

    var output = await CreateToolSet().InvokeAsync("product_db_count", new Dictionary<string, object>
    {
      ["collection"] = "Employer",
      ["filterJson"] = "{\"Active\":true}"
    });

    using var document = JsonDocument.Parse(output);
    var root = document.RootElement;

    Assert.Equal(19, root.GetProperty("count").GetInt64());
    Assert.Equal(DevTenant, root.GetProperty("database").GetString());

    var query = root.GetProperty("query");
    Assert.Equal("Employer", query.GetProperty("collection").GetString());
    Assert.Equal("{\"Active\":true}", query.GetProperty("filterJson").GetString());
    Assert.Equal("db.Employer.countDocuments({\"Active\":true})", query.GetProperty("mongoShell").GetString());
  }

  [Fact]
  public async Task Find_Output_CarriesDocumentsAndQuery()
  {
    _productRead
      .FindAsync("Employer", null, null, null, null, 20, Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseFindResult(
        "Employer",
        new List<string> { "{ }", "{ }" },
        new ProductDatabaseQuery(DevTenant, "find", "Employer", null, null, null, 20)));

    var output = await CreateToolSet().InvokeAsync("product_db_find", new Dictionary<string, object>
    {
      ["collection"] = "Employer"
    });

    using var document = JsonDocument.Parse(output);
    Assert.Equal(2, document.RootElement.GetProperty("count").GetInt32());
    Assert.Equal(
      "db.Employer.find({}).limit(20)",
      document.RootElement.GetProperty("query").GetProperty("mongoShell").GetString());
  }

  [Fact]
  public void ToolSet_ClaimsOnlyItsOwnTools()
  {
    var toolSet = CreateToolSet();

    Assert.True(toolSet.Handles("product_db_count"));
    Assert.True(toolSet.Handles("product_db_find"));
    Assert.True(toolSet.Handles("product_db_list_collections"));
    Assert.True(toolSet.Handles("product_db_aggregate"));
    Assert.True(toolSet.Handles("product_db_explain"));
    Assert.True(toolSet.Handles("product_db_indexes"));
    Assert.True(toolSet.Handles("product_db_stats"));
    Assert.False(toolSet.Handles("orchestrator_db_read_count"));
  }

  /// <summary>O plano precisa chegar destilado: o JSON cru do explain tem centenas de
  /// linhas e nao cabe no prompt. O que decide a recomendacao sao estes campos.</summary>
  [Fact]
  public async Task Explain_SurfacesTheEvidenceThatSupportsAnIndexRecommendation()
  {
    var read = Substitute.For<IProductDatabaseReadService>();
    read.DefaultDatabase.Returns(DevTenant);
    read.ExplainAsync("Employee", Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseExplainResult(
        "Employee", "COLLSCAN", null, 818_000, 12, 4200, "{}",
        new ProductDatabaseQuery(DevTenant, "explain", "Employee", "{\"Cnpj\":null}")));

    var output = await new ProductDatabaseReadMcpToolSet(read).InvokeAsync(
      "product_db_explain",
      new Dictionary<string, object> { ["collection"] = "Employee", ["filterJson"] = "{\"Cnpj\":null}" });

    using var document = JsonDocument.Parse(output);

    Assert.Equal("COLLSCAN", document.RootElement.GetProperty("stage").GetString());
    Assert.Equal(818_000, document.RootElement.GetProperty("documentsExamined").GetInt64());
    Assert.Equal(12, document.RootElement.GetProperty("documentsReturned").GetInt64());
    Assert.True(document.RootElement.GetProperty("suggestsMissingIndex").GetBoolean());
  }

  /// <summary>Zero acessos descreve a janela observada, sem provar que o indice pode ser removido.</summary>
  [Fact]
  public async Task Indexes_ReportsOnlyObservedAccesses()
  {
    var read = Substitute.For<IProductDatabaseReadService>();
    read.DefaultDatabase.Returns(DevTenant);
    read.GetIndexesAsync("Employee", Arg.Any<string?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseIndexesResult(
        "Employee",
        [
          new ProductDatabaseIndex("_id_", "{ \"_id\": 1 }", true, 5000),
          new ProductDatabaseIndex("Legado_1", "{ \"Legado\": 1 }", false, 0)
        ],
        new ProductDatabaseQuery(DevTenant, "indexes", "Employee")));

    var output = await new ProductDatabaseReadMcpToolSet(read).InvokeAsync(
      "product_db_indexes", new Dictionary<string, object> { ["collection"] = "Employee" });

    using var document = JsonDocument.Parse(output);
    var indexes = document.RootElement.GetProperty("indexes").EnumerateArray().ToList();

    Assert.False(indexes[0].GetProperty("noObservedAccess").GetBoolean());
    Assert.True(indexes[1].GetProperty("noObservedAccess").GetBoolean());
    Assert.False(indexes[1].TryGetProperty("unused", out _));
  }

  [Fact]
  public void DiagnosticTools_TellTheModelToDiagnoseBeforeRecommending()
  {
    var explain = Assert.Single(CreateToolSet().Tools, tool => tool.Name == "product_db_explain");

    Assert.Contains("COLLSCAN", explain.Description);
    Assert.Contains("chute", explain.Description);
  }

  [Fact]
  public void Tools_WarnAboutTheActiveFilterInTheDescription()
  {
    var toolSet = CreateToolSet();

    var count = Assert.Single(toolSet.Tools, tool => tool.Name == "product_db_count");
    Assert.Contains("Active", count.Description);
  }

  /// <summary>A descricao da tool precisa dizer que $out e $merge sao recusados: o
  /// modelo escolhe o estagio lendo isso, e propor o que sera negado gasta uma rodada
  /// inteira para nao entregar nada.</summary>
  [Fact]
  public void AggregateTool_WarnsAboutForbiddenStages()
  {
    var aggregate = Assert.Single(CreateToolSet().Tools, tool => tool.Name == "product_db_aggregate");

    Assert.Contains("$out", aggregate.Description);
    Assert.Contains("$merge", aggregate.Description);
    Assert.Contains("leitura", aggregate.Description);
  }

  [Fact]
  public async Task Aggregate_CarriesThePipelineThatActuallyRan()
  {
    var read = Substitute.For<IProductDatabaseReadService>();
    read.DefaultDatabase.Returns(DevTenant);
    read.AggregateAsync("Employee", Arg.Any<string>(), null, Arg.Any<int?>(), Arg.Any<CancellationToken>())
      .Returns(new ProductDatabaseAggregateResult(
        "Employee",
        ["{ \"_id\": 1, \"total\": 42 }"],
        new ProductDatabaseQuery(
          DevTenant, "aggregate", "Employee",
          PipelineJson: "[{ \"$match\" : { \"Active\" : true } }, { \"$limit\" : 200 }]")));

    var output = await new ProductDatabaseReadMcpToolSet(read).InvokeAsync(
      "product_db_aggregate",
      new Dictionary<string, object>
      {
        ["collection"] = "Employee",
        ["pipelineJson"] = "[{\"$match\":{\"Active\":true}}]"
      });

    using var document = JsonDocument.Parse(output);
    var query = document.RootElement.GetProperty("query");

    Assert.Equal("aggregate", document.RootElement.GetProperty("operation").GetString());
    Assert.Contains("$limit", query.GetProperty("pipelineJson").GetString());
    Assert.Contains("db.Employee.aggregate(", query.GetProperty("mongoShell").GetString());
  }
}
