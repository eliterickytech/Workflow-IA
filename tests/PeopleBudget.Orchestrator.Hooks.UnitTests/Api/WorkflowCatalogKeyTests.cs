using PeopleBudget.Orchestrator.Hooks.Infrastructure.Api;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Api;

/// <summary>
/// O catalogo passa a anunciar o identificador ESTAVEL (RIC-254): quem le a lista tem de
/// ver <c>sdd-simple</c>, nao o nome de exibicao que o Portal pode renomear.
/// </summary>
public class WorkflowCatalogKeyTests
{
  [Fact]
  public void ComCatalogKey_AnunciaAChaveEstavel()
  {
    const string payload = """
      [
        { "name": "SDD - Fullstack", "catalogKey": "sdd-simple", "isActive": true,
          "catalogTitle": "Workflow SDD Simple" }
      ]
      """;

    var result = OrchestratorApiClient.ParseCatalogPayload(payload);

    Assert.Equal("sdd-simple", Assert.Single(result.Entries).Name);
  }

  [Fact]
  public void SemCatalogKey_CaiNoNome()
  {
    const string payload = """
      [
        { "name": "basic", "isActive": true, "catalogTitle": "Workflow Basic" }
      ]
      """;

    var result = OrchestratorApiClient.ParseCatalogPayload(payload);

    Assert.Equal("basic", Assert.Single(result.Entries).Name);
  }
}
