using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Api;

/// <summary>
/// RIC-180: o parse do catalogo de workflows (GET /api/workflows) nao tinha nenhuma
/// cobertura — os filtros de nome/isActive/catalogTitle e o payload invalido eram
/// justamente o que mascarava o defeito no gate.
/// </summary>
public class OrchestratorApiClientCatalogTests
{
  private const string ThreeWorkflows = """
    [
      { "name": "basic", "isActive": true, "catalogTitle": "Workflow Basic" },
      { "name": "middle", "catalogTitle": "Workflow Middle" },
      { "name": "sdd-simple", "isActive": true, "catalogTitle": "Workflow SDD Simple" }
    ]
    """;

  /// <summary>isActive ausente conta como ativo (o payload do portal nem sempre traz
  /// o campo); os tres entram no catalogo.</summary>
  [Fact]
  public void ParseCatalogPayload_KeepsActiveWorkflowsWithTitle()
  {
    var result = OrchestratorApiClient.ParseCatalogPayload(ThreeWorkflows);

    Assert.True(result.IsAvailable);
    Assert.Equal(["basic", "middle", "sdd-simple"], result.Entries.Select(e => e.Name));
    Assert.Equal("Workflow Basic", result.Entries[0].Title);
  }

  [Fact]
  public void ParseCatalogPayload_DropsInactiveNamelessAndUntitled()
  {
    var raw = """
      [
        { "name": "basic", "isActive": true, "catalogTitle": "Workflow Basic" },
        { "name": "DISCOVERY", "isActive": false, "catalogTitle": "Descoberta" },
        { "name": "", "isActive": true, "catalogTitle": "Sem nome" },
        { "name": "DECISION-ARCHITECT", "isActive": true }
      ]
      """;

    var result = OrchestratorApiClient.ParseCatalogPayload(raw);

    Assert.True(result.IsAvailable);
    var entry = Assert.Single(result.Entries);
    Assert.Equal("basic", entry.Name);
  }

  /// <summary>Leitura ok e lista vazia = catalogo REALMENTE vazio: o gate deve dizer
  /// isso, nao "indisponivel".</summary>
  [Fact]
  public void ParseCatalogPayload_EmptyArrayIsAvailableAndEmpty()
  {
    var result = OrchestratorApiClient.ParseCatalogPayload("[]");

    Assert.True(result.IsAvailable);
    Assert.Empty(result.Entries);
    Assert.Equal(EWorkflowCatalogFailure.None, result.Failure);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(null)]
  [InlineData("{ \"error\": \"unauthorized\" }")]
  [InlineData("nao e json")]
  public void ParseCatalogPayload_NonArrayPayloadIsInvalid(string? raw)
  {
    var result = OrchestratorApiClient.ParseCatalogPayload(raw);

    Assert.False(result.IsAvailable);
    Assert.Equal(EWorkflowCatalogFailure.InvalidPayload, result.Failure);
    Assert.Empty(result.Entries);
  }
}
