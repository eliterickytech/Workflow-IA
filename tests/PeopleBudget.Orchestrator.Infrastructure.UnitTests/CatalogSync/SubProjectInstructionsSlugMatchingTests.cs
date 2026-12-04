using Microsoft.Extensions.Logging.Abstractions;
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
/// Regressao (RIC-191): o matching arquivo-instrucao compara Slug(Title) com
/// Slug(fileKey) — arquivo com PONTO no nome (ex.: HR.PeopleBudget.Library.Domain.md)
/// deve casar com a instrucao de titulo homonimo. Antes o lado do arquivo era cru:
/// o item classificava NewInFile, o Seed criava DUPLICATA e o Prune apagava o
/// ARQUIVO (pending-removal de familia DbToFile).
/// </summary>
[Collection("mongo")]
public class SubProjectInstructionsSlugMatchingTests
{
  private const string ProjectSlug = "hr-peoplebudget";
  private static readonly CatalogSyncScope Scope = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoFixture _fixture;
  private readonly MongoProjectRepository _projects;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly CanonicalContentHasher _hasher = new();

  public SubProjectInstructionsSlugMatchingTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<ProjectAggregate>("projects");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _projects = new MongoProjectRepository(fixture.Database);
    _families = new MongoCatalogFamilyRepository(fixture.Database);
  }

  private CatalogSyncService BuildService(string root)
  {
    var store = new MongoCatalogSyncStore(_fixture.Database);
    var family = new SubProjectInstructionsCatalogSyncFamily(_projects);
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
    return new CatalogSyncService(resolver, _hasher, store, _families,
      new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);
  }

  [Fact]
  public async Task Seed_DottedFileName_MatchesExistingInstruction_NoDuplicate()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    try
    {
      Directory.CreateDirectory(Path.Combine(root, ".ai"));
      await _families.AddAsync(CatalogFamily.Create(
        "subproject-instructions", "Instrucoes de subprojeto", ESyncDirection.DbToFile, ESyncTrigger.Always, Guid.NewGuid()));

      var project = ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid());
      var sub = project.AddSubProject("Library", null, "lib", null, null, Guid.NewGuid());
      project.SetSubProjectStackKey(sub.Id, "library");
      const string content = "# dominio da library";
      project.AddSubProjectInstruction(sub.Id, "Instrucoes", "HR.PeopleBudget.Library.Domain", content, 1);
      await _projects.AddAsync(project);

      var dir = Path.Combine(root, ".ai", ProjectSlug, "stack", "library", "instructions");
      Directory.CreateDirectory(dir);
      await File.WriteAllTextAsync(Path.Combine(dir, "HR.PeopleBudget.Library.Domain.md"), content);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.Unchanged, item.Kind);

      var after = (await _projects.GetAllAsync()).Single()
        .SubProjects.Single().Instructions;
      var instruction = Assert.Single(after);
      Assert.Equal("HR.PeopleBudget.Library.Domain", instruction.Title);
      Assert.NotNull(instruction.Provenance);
    }
    finally { Directory.Delete(root, true); }
  }
}
