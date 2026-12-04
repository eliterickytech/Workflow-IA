using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// Item criado no PORTAL, sem arquivo em disco, tem de aparecer na varredura de uma familia
/// DbToFile — e o caso de Export.
///
/// <para>Regressao real: a guarda era <c>if (db.Provenance is null || fileKeys.Contains(...))
/// continue;</c>. Como <c>Provenance</c> so e preenchido em IMPORT, todo item nascido no Portal
/// era invisivel para o sync: cadastrava, gravava no banco, e o arquivo nunca era materializado.
/// Quem consome o disco — ma-hooks, agentes — nunca via. Passou despercebido porque os itens
/// antigos vieram todos de arquivo e tinham Provenance; o buraco so aparece na CRIACAO.</para>
/// </summary>
[Collection("mongo")]
public class PortalCreatedItemIsExportedTests
{
  private readonly MongoFixture _fixture;
  private readonly MongoPromptTemplateRepository _templates;
  private readonly MongoProjectRepository _projects;

  public PortalCreatedItemIsExportedTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<PromptTemplate>("prompt_templates");
    fixture.Reset<ProjectAggregate>("projects");
    _templates = new MongoPromptTemplateRepository(fixture.Database);
    _projects = new MongoProjectRepository(fixture.Database);
  }

  [Fact]
  public async Task TemplateAposentado_NaoReentraPeloDiscoOuPeloBanco()
  {
    var name = "_shared/templates/sdd/spec-template.md";
    await _templates.AddAsync(PromptTemplate.Create(name, "legado", Guid.NewGuid(), groupBy: "file-template"));
    var repoRoot = Path.Combine(Path.GetTempPath(), $"pb-retired-{Guid.NewGuid():N}");
    var file = Path.Combine(repoRoot, ".ai", name.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    await File.WriteAllTextAsync(file, "legado");
    try
    {
      var family = new TemplatesCatalogSyncFamily(_templates, _projects);
      Assert.Empty(await family.ScanAsync(repoRoot, CatalogSyncScope.System, null));
      Assert.False(await family.ImportAsync(new CatalogSyncItem
      {
        Family = "templates", Key = name, SourcePath = ".ai/" + name, FileContent = "legado"
      }, repoRoot, Guid.NewGuid()));
    }
    finally
    {
      Directory.Delete(repoRoot, recursive: true);
    }
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task SincronizacaoDoAmbiente_GravaTemplateDoBancoComBaseline(bool arquivoExistente)
  {
    var name = "_shared/templates/spec-assistant/prompt/tecnico.md";
    var content = "Refinamento tecnico simplificado";
    await _templates.AddAsync(PromptTemplate.Create(name, content, Guid.NewGuid(), groupBy: "file-template"));
    var repoRoot = Path.Combine(Path.GetTempPath(), $"pb-environment-template-{Guid.NewGuid():N}");
    var file = Path.Combine(repoRoot, ".ai", name.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    if (arquivoExistente)
      await File.WriteAllTextAsync(file, "Template antigo");
    try
    {
      var family = new TemplatesCatalogSyncFamily(_templates, _projects);
      var hasher = new CanonicalContentHasher();
      var runner = new CatalogFamilyDelegatingRunner([family], hasher, "templates", "templates");
      var context = new SyncContext(Guid.NewGuid(), Guid.Empty, repoRoot, new HashSet<string>(),
        (_, _, _) => Task.CompletedTask);

      var outcome = await runner.RunAsync(context, CancellationToken.None);

      Assert.Equal(ESyncStatus.Completed, outcome.Status);
      Assert.Equal(content, await File.ReadAllTextAsync(file));
      var item = Assert.Single(await family.ScanAsync(repoRoot, CatalogSyncScope.System, null));
      Assert.Equal(hasher.ComputeHash(content), item.BaselineHash);
    }
    finally
    {
      Directory.Delete(repoRoot, recursive: true);
    }
  }

  [Fact]
  public async Task TemplateSemProvenanceEntraNaVarreduraComoItemDeExport()
  {
    var name = "_shared/templates/hooks/exemplo_hook/context-exemplo.md";
    var template = PromptTemplate.Create(
      name, "Conteudo do template", Guid.NewGuid(), "Exemplo", "file-template");

    await _templates.AddAsync(template);

    var repoRoot = Path.Combine(Path.GetTempPath(), $"pb-sync-{Guid.NewGuid():N}");
    Directory.CreateDirectory(Path.Combine(repoRoot, ".ai", "_shared", "templates"));

    try
    {
      var family = new TemplatesCatalogSyncFamily(_templates, _projects);
      var items = await family.ScanAsync(repoRoot, CatalogSyncScope.System, activity: null);

      var item = Assert.Single(items, i => i.Key == name);

      Assert.Null(item.FileContent);
      Assert.Equal("Conteudo do template", item.DbContent);
      Assert.Equal($".ai/{name}", item.SourcePath);
      Assert.Null(item.BaselineHash);
    }
    finally
    {
      if (Directory.Exists(repoRoot)) Directory.Delete(repoRoot, recursive: true);
    }
  }

  [Fact]
  public async Task TemplateComArquivoEmDiscoNaoDuplicaNaVarredura()
  {
    var name = "_shared/templates/hooks/exemplo_hook/context-com-arquivo.md";
    var template = PromptTemplate.Create(
      name, "Conteudo do banco", Guid.NewGuid(), "Exemplo", "file-template");

    await _templates.AddAsync(template);

    var repoRoot = Path.Combine(Path.GetTempPath(), $"pb-sync-{Guid.NewGuid():N}");
    var filePath = Path.Combine(repoRoot, ".ai", name.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
    await File.WriteAllTextAsync(filePath, "Conteudo do disco");

    try
    {
      var family = new TemplatesCatalogSyncFamily(_templates, _projects);
      var items = await family.ScanAsync(repoRoot, CatalogSyncScope.System, activity: null);

      var item = Assert.Single(items, i => i.Key == name);

      Assert.Equal("Conteudo do disco", item.FileContent);
      Assert.Equal("Conteudo do banco", item.DbContent);
    }
    finally
    {
      if (Directory.Exists(repoRoot)) Directory.Delete(repoRoot, recursive: true);
    }
  }
}
