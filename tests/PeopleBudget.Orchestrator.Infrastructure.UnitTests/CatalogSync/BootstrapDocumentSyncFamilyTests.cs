using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Bootstrap;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Shared.Text;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// A familia <c>bootstrap</c> (RIC-280) grava na raiz o AGENTS.md RENDERIZADO do projeto do
/// escopo, e so dele. Escopo de sistema nao produz item; o arquivo nunca volta para o banco e
/// nunca e removido como orfao.
/// </summary>
public class BootstrapDocumentSyncFamilyTests
{
  private readonly IBootstrapDocumentRepository _documents = Substitute.For<IBootstrapDocumentRepository>();
  private readonly Guid _projectId = Guid.NewGuid();

  private BootstrapDocumentSyncFamily Familia() => new(_documents);

  private static string NovaRaiz()
  {
    var raiz = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(raiz, ".ai"));
    return raiz;
  }

  private BootstrapDocument Renderizado(string texto)
  {
    var doc = BootstrapDocument.CreateForProject(_projectId, BootstrapDocument.AgentsFileName, Guid.NewGuid());
    doc.ApplyRender(texto, CanonicalContent.Hash(texto), CanonicalContent.Hash(texto), SemanticVersion.Initial, Guid.NewGuid());
    _documents.ListByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(new List<BootstrapDocument> { doc });
    return doc;
  }

  [Fact]
  public async Task Scan_EscopoDeSistema_NaoProduzItem()
  {
    Renderizado("# x");

    var itens = await Familia().ScanAsync(NovaRaiz(), CatalogSyncScope.System, null);

    Assert.Empty(itens);
  }

  [Fact]
  public async Task Scan_ProjetoRenderizado_TrazOTextoDoBancoENaoTemBaseline()
  {
    Renderizado("# WorkflowAI 1.0.0");

    var itens = await Familia().ScanAsync(NovaRaiz(), new CatalogSyncScope(Guid.NewGuid(), _projectId), null);

    var item = Assert.Single(itens);
    Assert.Equal("AGENTS.md", item.SourcePath);
    Assert.Equal("# WorkflowAI 1.0.0", item.DbContent);
    Assert.Null(item.FileContent);
    Assert.Null(item.BaselineHash);
  }

  [Fact]
  public async Task Scan_ProjetoSemRenderizacao_NaoProduzItem()
  {
    var semRender = BootstrapDocument.CreateForProject(_projectId, BootstrapDocument.AgentsFileName, Guid.NewGuid());
    _documents.ListByProjectAsync(_projectId, Arg.Any<CancellationToken>())
      .Returns(new List<BootstrapDocument> { semRender });

    var itens = await Familia().ScanAsync(NovaRaiz(), new CatalogSyncScope(Guid.NewGuid(), _projectId), null);

    Assert.Empty(itens);
  }

  [Fact]
  public async Task Export_GravaNaRaizSemBom_EDepoisOScanVeOsDoisLadosIguais()
  {
    Renderizado("# WorkflowAI 1.0.0\n\nconteudo");
    var raiz = NovaRaiz();
    var familia = Familia();
    var escopo = new CatalogSyncScope(Guid.NewGuid(), _projectId);

    var itens = await familia.ScanAsync(raiz, escopo, null);
    Assert.True(await familia.ExportAsync(itens[0], raiz, Guid.NewGuid()));

    var bytes = await File.ReadAllBytesAsync(Path.Combine(raiz, "AGENTS.md"));
    Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "BOM gravado");

    var depois = await familia.ScanAsync(raiz, escopo, null);
    Assert.Equal(depois[0].DbContent, depois[0].FileContent);
  }

  [Fact]
  public async Task Export_SobrescreveEdicaoLocal()
  {
    Renderizado("# do banco");
    var raiz = NovaRaiz();
    await File.WriteAllTextAsync(Path.Combine(raiz, "AGENTS.md"), "# editado a mao");
    var familia = Familia();

    var itens = await familia.ScanAsync(raiz, new CatalogSyncScope(Guid.NewGuid(), _projectId), null);
    Assert.Equal("# editado a mao", itens[0].FileContent);
    await familia.ExportAsync(itens[0], raiz, Guid.NewGuid());

    Assert.Equal("# do banco", await File.ReadAllTextAsync(Path.Combine(raiz, "AGENTS.md")));
  }

  [Fact]
  public async Task Import_EAdopt_SaoNoOp_EOrfaoNuncaERemovido()
  {
    Renderizado("# x");
    var raiz = NovaRaiz();
    var familia = Familia();
    var itens = await familia.ScanAsync(raiz, new CatalogSyncScope(Guid.NewGuid(), _projectId), null);

    Assert.False(await familia.ImportAsync(itens[0], raiz, Guid.NewGuid()));
    Assert.False(await familia.AdoptBaselineAsync(itens[0], Guid.NewGuid()));
    Assert.False(await familia.RemoveOrphanAsync(itens[0], raiz));
  }
}
