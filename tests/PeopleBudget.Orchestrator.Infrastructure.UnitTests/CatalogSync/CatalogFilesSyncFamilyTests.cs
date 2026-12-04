using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using CatalogFileAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.CatalogFile.CatalogFile;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-191: carga inicial dos arquivos .ai/ sem aggregate dedicado via familia
/// catalog-files + modo Seed. O Seed cria a definicao da familia quando ausente
/// (upsert-se-ausente, sem migration), importa conteudo FULL com ProjectId
/// estruturado (null = _shared/hooks; Guid = area com slug de projeto), ignora
/// areas sem projeto correspondente e respeita as exclusoes (bin de hooks,
/// stack/&lt;key&gt;/instructions|diagram gerenciados pelas familias de subprojeto).
/// </summary>
[Collection("mongo")]
public class CatalogFilesSyncFamilyTests
{
  private const string ProjectSlug = "hr-peoplebudget";
  private static readonly CatalogSyncScope Scope = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoFixture _fixture;
  private readonly MongoCatalogFileRepository _files;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly MongoProjectRepository _projects;
  private readonly CanonicalContentHasher _hasher = new();

  public CatalogFilesSyncFamilyTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<CatalogFileAggregate>("catalog_files");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<ProjectAggregate>("projects");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _files = new MongoCatalogFileRepository(fixture.Database);
    _families = new MongoCatalogFamilyRepository(fixture.Database);
    _projects = new MongoProjectRepository(fixture.Database);
  }

  private CatalogSyncService BuildService(string root)
  {
    var store = new MongoCatalogSyncStore(_fixture.Database);
    var family = new CatalogFilesSyncFamily(_files, _projects, _families, NullLogger<CatalogFilesSyncFamily>.Instance);
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
    return new CatalogSyncService(resolver, _hasher, store, _families,
      new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);
  }

  private static string NewRoot()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai"));
    return root;
  }

  private static void WriteFile(string root, string relative, string content)
  {
    var abs = Path.Combine(root, ".ai", relative.Replace('/', Path.DirectorySeparatorChar));
    Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
    File.WriteAllText(abs, content);
  }

  [Fact]
  public async Task Scan_reports_database_and_file_reading_before_materialization()
  {
    var root = NewRoot();
    try
    {
      WriteFile(root, "_shared/agents/test.md", "conteudo");
      var progress = new List<string>();
      var scope = Scope with { ReportProgress = item => { progress.Add(item); return Task.CompletedTask; } };
      var family = new CatalogFilesSyncFamily(_files, _projects, _families, NullLogger<CatalogFilesSyncFamily>.Instance);
      await family.ScanAsync(root, scope, null);
      Assert.Equal("Consultando arquivos de catalogo no banco", progress[0]);
      Assert.Contains("Consultando projetos do catalogo", progress);
      Assert.Contains("Lendo .ai/_shared/agents/test.md", progress);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Sync_query_includes_shared_and_selected_projects_but_excludes_lessons()
  {
    var selected = Guid.NewGuid();
    var other = Guid.NewGuid();
    foreach (var item in new[]
    {
      CatalogFileAggregate.Create("_shared/agents/shared.md", "agents", "shared", Guid.NewGuid()),
      CatalogFileAggregate.Create("selected/agents/a.md", "agents", "selected", Guid.NewGuid(), selected),
      CatalogFileAggregate.Create("other/agents/b.md", "agents", "other", Guid.NewGuid(), other),
      CatalogFileAggregate.Create("selected/lessons.md", "lessons-learned", "lesson", Guid.NewGuid(), selected),
    })
      await _files.AddAsync(item);

    var scoped = await _files.ListForSyncAsync([selected]);
    Assert.Equal(new[] { "_shared/agents/shared.md", "selected/agents/a.md" }, scoped.Select(f => f.Name));
    Assert.Equal(new[] { "shared", "selected" }, scoped.Select(f => f.Content));
    Assert.Single(await _files.ListForSyncAsync([]));
    Assert.Equal(3, (await _files.ListForSyncAsync(null)).Count);
  }

  [Fact]
  public async Task Seed_ImportsFullContent_CreatesDefinition_AndScopesByArea()
  {
    var root = NewRoot();
    try
    {
      var project = ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid());
      await _projects.AddAsync(project);

      WriteFile(root, "_shared/agents/developer.agent.md", "# developer agent");
      WriteFile(root, "_shared/guardrails/global.guardrails.md", "# guardrails");
      WriteFile(root, "hooks/README.md", "# hooks");
      WriteFile(root, "hooks/bin/tool.md", "compilado, fora do sync");
      WriteFile(root, $"{ProjectSlug}/config.json", "{ \"workflows\": {} }");
      WriteFile(root, $"{ProjectSlug}/PROJECT.md", "# renderizado pela familia bootstrap");
      WriteFile(root, $"{ProjectSlug}/guardrails/pr.md", "# regras de PR");
      WriteFile(root, $"{ProjectSlug}/stack/business-rules/regras.md", "# regras de negocio");
      WriteFile(root, "area-sem-projeto/agents/orfao.md", "# sem projeto cadastrado");

      await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      var definition = await _families.GetByNameAsync("catalog-files");
      Assert.NotNull(definition);
      Assert.Equal(ESyncDirection.DbToFile, definition!.Direction);
      Assert.Equal(ESyncTrigger.Always, definition.Trigger);

      var docs = (await _files.ListAsync()).ToDictionary(f => f.Name);
      Assert.Equal(5, docs.Count);

      Assert.Equal("# developer agent", docs["_shared/agents/developer.agent.md"].Content);
      Assert.Equal("agents", docs["_shared/agents/developer.agent.md"].Category);
      Assert.Null(docs["_shared/agents/developer.agent.md"].ProjectId);

      Assert.Equal("hooks", docs["hooks/README.md"].Category);
      Assert.Null(docs["hooks/README.md"].ProjectId);
      Assert.DoesNotContain("hooks/bin/tool.md", docs.Keys);

      Assert.DoesNotContain($"{ProjectSlug}/config.json", docs.Keys);
      Assert.Equal("guardrails", docs[$"{ProjectSlug}/guardrails/pr.md"].Category);
      Assert.Equal("stack", docs[$"{ProjectSlug}/stack/business-rules/regras.md"].Category);
      Assert.Equal(project.Id.Value, docs[$"{ProjectSlug}/stack/business-rules/regras.md"].ProjectId);

      Assert.DoesNotContain(docs.Keys, k => k.StartsWith("area-sem-projeto/"));
      Assert.DoesNotContain($"{ProjectSlug}/PROJECT.md", docs.Keys);

      var provenance = docs["_shared/agents/developer.agent.md"].Provenance;
      Assert.NotNull(provenance);
      Assert.Equal(_hasher.ComputeHash("# developer agent"), provenance!.ContentHash);
      Assert.Equal(".ai/_shared/agents/developer.agent.md", provenance.SourcePath);

      Assert.All(docs.Values, d => Assert.Equal(definition.Id.Value, d.FamilyId));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Seed_SkipsStackFilesManagedBySubProjectFamilies()
  {
    var root = NewRoot();
    try
    {
      var project = ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid());
      var sub = project.AddSubProject("FrontEnd", null, "spa", null, null, Guid.NewGuid());
      project.SetSubProjectStackKey(sub.Id, "frontend");
      await _projects.AddAsync(project);

      WriteFile(root, $"{ProjectSlug}/stack/frontend/instructions/frontend.instructions.md", "# gerenciado pela familia de subprojeto");
      WriteFile(root, $"{ProjectSlug}/stack/frontend/diagram/arquitetura.mmd", "graph TD;");
      WriteFile(root, $"{ProjectSlug}/stack/frontend/assets/notas.md", "# nao gerenciado, entra");

      await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      var names = (await _files.ListAsync()).Select(f => f.Name).ToList();
      Assert.DoesNotContain($"{ProjectSlug}/stack/frontend/instructions/frontend.instructions.md", names);
      Assert.DoesNotContain($"{ProjectSlug}/stack/frontend/diagram/arquitetura.mmd", names);
      Assert.Contains($"{ProjectSlug}/stack/frontend/assets/notas.md", names);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Seed_ReimportsChangedFile_AndKeepsDbOrphanUntouched()
  {
    var root = NewRoot();
    try
    {
      await _projects.AddAsync(ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid()));
      WriteFile(root, "_shared/agents/dev.agent.md", "v1");
      var service = BuildService(root);
      await service.RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      WriteFile(root, "_shared/agents/dev.agent.md", "v2 alterado");
      var orphan = CatalogFileAggregate.Create("_shared/agents/removido.agent.md", "agents", "so no banco", Guid.NewGuid());
      orphan.SetProvenance(new Domain.ValueObjects.CatalogProvenance(
        ".ai/_shared/agents/removido.agent.md", _hasher.ComputeHash("so no banco"), DateTime.UtcNow, ECatalogOrigin.File));
      await _files.AddAsync(orphan);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      var updated = await _files.GetByNameAsync("_shared/agents/dev.agent.md");
      Assert.Equal("v2 alterado", updated!.Content);

      var kept = await _files.GetByNameAsync("_shared/agents/removido.agent.md");
      Assert.NotNull(kept);
      var orphanItem = Assert.Single(result.Items, i => i.Key == "_shared/agents/removido.agent.md");
      Assert.Equal("none", orphanItem.Action);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task ConfiguracaoRetiradaFicaForaDasOperacoesDoCatalogo()
  {
    var root = NewRoot();
    try
    {
      var project = ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid());
      await _projects.AddAsync(project);
      WriteFile(root, "_shared/agents/developer.agent.md", "# developer agent");
      await BuildService(root).RunAsync(ECatalogSyncMode.Seed, Guid.NewGuid(), Scope);

      WriteFile(root, $"{ProjectSlug}/config.json", "{ \"workflows\": {}, \"authentication\": { \"token\": \"x\" } }");
      WriteFile(root, $"{ProjectSlug}/guardrails/stale.md", "# so no disco");
      await _files.AddAsync(CatalogFileAggregate.Create($"{ProjectSlug}/config.json", "config",
        "{}", Guid.NewGuid(), project.Id.Value));

      var pruned = await BuildService(root).RunAsync(ECatalogSyncMode.Prune, Guid.NewGuid(), Scope);

      Assert.DoesNotContain(pruned.Items, i => i.Key == $"{ProjectSlug}/config.json");
      Assert.Equal("pruned", pruned.Items.Single(i => i.Key == $"{ProjectSlug}/guardrails/stale.md").Action);
      Assert.True(File.Exists(Path.Combine(root, ".ai", ProjectSlug, "config.json")));
      Assert.False(File.Exists(Path.Combine(root, ".ai", ProjectSlug, "guardrails", "stale.md")));
    }
    finally { Directory.Delete(root, true); }
  }
}
