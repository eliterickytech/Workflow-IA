using PeopleBudget.Orchestrator.Application.Interfaces.Bootstrap;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// O texto renderizado no banco e cache: a varredura da familia bootstrap re-renderiza o projeto
/// do escopo ANTES de comparar com o disco, senao a sincronizacao exporta versao velha depois de
/// uma migration trocar o modelo. Falha no refresh nao derruba a varredura.
/// </summary>
public class BootstrapDocumentSyncFamilyRefreshTests
{
  private readonly IBootstrapDocumentRepository _documents = Substitute.For<IBootstrapDocumentRepository>();
  private readonly IBootstrapDocumentService _bootstrap = Substitute.For<IBootstrapDocumentService>();

  private static BootstrapDocument Rendered(Guid projectId, string texto)
  {
    var doc = BootstrapDocument.CreateForProject(projectId, BootstrapDocument.AgentsFileName, Guid.NewGuid());
    doc.ApplyRender(texto, CanonicalContent.Hash(texto), CanonicalContent.Hash(texto), SemanticVersion.Initial, Guid.NewGuid());
    return doc;
  }

  [Fact]
  public async Task Scan_ReRenderizaOProjetoDoEscopo_AntesDeListar()
  {
    var scope = new CatalogSyncScope(Guid.NewGuid(), Guid.NewGuid());
    _documents.ListByProjectAsync(scope.ProjectId, Arg.Any<CancellationToken>())
      .Returns([Rendered(scope.ProjectId, "# novo")]);

    var itens = await new BootstrapDocumentSyncFamily(_documents, _bootstrap).ScanAsync(Path.GetTempPath(), scope, null);

    await _bootstrap.Received(1).RefreshProjectAsync(scope.ProjectId, scope.UserId, Arg.Any<CancellationToken>());
    Assert.Equal("# novo", Assert.Single(itens).DbContent);
  }

  [Fact]
  public async Task ReadOnlyInspectionDoesNotRefreshOrPublishBootstrapDocuments()
  {
    var scope = new CatalogSyncScope(Guid.NewGuid(), Guid.NewGuid()) { ReadOnly = true };
    _documents.ListByProjectAsync(scope.ProjectId, Arg.Any<CancellationToken>()).Returns([Rendered(scope.ProjectId, "# registrado")]);
    var items = await new BootstrapDocumentSyncFamily(_documents, _bootstrap).ScanAsync(Path.GetTempPath(), scope, null);
    Assert.Equal("# registrado", Assert.Single(items).DbContent);
    await _bootstrap.DidNotReceiveWithAnyArgs().RefreshProjectAsync(default, default);
  }

  [Fact]
  public async Task Scan_EscopoDeSistema_NaoRenderizaNemLista()
  {
    var itens = await new BootstrapDocumentSyncFamily(_documents, _bootstrap).ScanAsync(Path.GetTempPath(), CatalogSyncScope.System, null);

    Assert.Empty(itens);
    await _bootstrap.DidNotReceiveWithAnyArgs().RefreshProjectAsync(default, default);
  }

  [Fact]
  public async Task Scan_RefreshFalhou_ExportaOTextoDoBanco()
  {
    var scope = new CatalogSyncScope(Guid.NewGuid(), Guid.NewGuid());
    _bootstrap.RefreshProjectAsync(default, default).ReturnsForAnyArgs<Task<IReadOnlyList<Application.DTOs.BootstrapDocumentDto>>>(
      _ => throw new InvalidOperationException("banco fora"));
    _documents.ListByProjectAsync(scope.ProjectId, Arg.Any<CancellationToken>())
      .Returns([Rendered(scope.ProjectId, "# cache")]);

    var itens = await new BootstrapDocumentSyncFamily(_documents, _bootstrap).ScanAsync(Path.GetTempPath(), scope, null);

    Assert.Equal("# cache", Assert.Single(itens).DbContent);
  }
}
