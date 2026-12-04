using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// Materializacao de instrucao e diagrama criados pelo Portal.
///
/// <para>A segunda passada do scan exigia <c>Provenance</c> para montar o
/// <c>SourcePath</c>, mas proveniencia so existe em registro que ja veio de arquivo.
/// Instrucao nascida na tela ficava presa no banco: invisivel para o RAG, que indexa
/// disco, e para a CLI, que le arquivo. Eram 14 de 27 instrucoes do projeto.</para>
/// </summary>
[Collection("mongo")]
public class SubProjectPortalMaterializationTests
{
  private const string Slug = "hr-peoplebudget";
  private const string StackKey = "management";

  private readonly MongoFixture _fixture;
  private readonly MongoProjectRepository _projects;
  private readonly CanonicalContentHasher _hasher = new();

  public SubProjectPortalMaterializationTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<ProjectAggregate>("projects");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _projects = new MongoProjectRepository(fixture.Database);
  }

  private static string NewRoot()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai"));
    return root;
  }

  private async Task<ProjectAggregate> SeedProjectAsync(string instructionTitle)
  {
    var project = ProjectAggregate.Create("HR PeopleBudget", Slug, "teste", Guid.NewGuid());
    var sub = project.AddSubProject("Management", null, "teste", null, null, Guid.NewGuid());
    sub.SetStackKey(StackKey);
    sub.AddInstruction("Instrucoes", instructionTitle, "# conteudo criado na tela", 1);
    await _projects.AddAsync(project);
    return project;
  }

  [Fact]
  public async Task InstrucaoSemProveniencia_GanhaCaminhoPorConvencao_NoScan()
  {
    var root = NewRoot();
    try
    {
      await SeedProjectAsync("management-arquitetura");

      var family = new SubProjectInstructionsCatalogSyncFamily(_projects);
      var items = await family.ScanAsync(root, CatalogSyncScope.System, null);

      var item = Assert.Single(items, i => i.Key.Contains("management-arquitetura"));
      Assert.Equal($".ai/{Slug}/stack/{StackKey}/instructions/management-arquitetura.md", item.SourcePath);
      Assert.Null(item.FileContent);
      Assert.Equal("# conteudo criado na tela", item.DbContent);
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }

  [Fact]
  public async Task Apply_EscreveOArquivoEmDisco_ERegistraProveniencia()
  {
    var root = NewRoot();
    try
    {
      await SeedProjectAsync("management-convencoes");

      var family = new SubProjectInstructionsCatalogSyncFamily(_projects);
      var store = new MongoCatalogSyncStore(_fixture.Database);
      var families = new MongoCatalogFamilyRepository(_fixture.Database);
      await families.AddAsync(CatalogFamily.Create(
        family.Family, "Instrucoes de subprojeto",
        ESyncDirection.DbToFile, ESyncTrigger.Always, Guid.NewGuid()));
      var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
      var service = new CatalogSyncService(resolver, _hasher, store, families,
        new ICatalogSyncFamily[] { family },
        Microsoft.Extensions.Logging.Abstractions.NullLogger<CatalogSyncService>.Instance);

      await service.RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), CatalogSyncScope.System,
        ESyncDirection.DbToFile);

      var esperado = Path.Combine(root, ".ai", Slug, "stack", StackKey, "instructions",
        "management-convencoes.md");
      Assert.True(File.Exists(esperado), $"esperava o arquivo materializado em {esperado}");
      Assert.Equal("# conteudo criado na tela", await File.ReadAllTextAsync(esperado));

      var salvo = await _projects.GetBySlugAsync(Slug);
      var instrucao = salvo!.SubProjects.First().Instructions.First();
      Assert.NotNull(instrucao.Provenance);
      Assert.Equal(ECatalogOrigin.Portal, instrucao.Provenance!.Origin);
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }
}
