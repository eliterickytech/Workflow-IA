using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using Microsoft.Extensions.Options;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Specifications;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using SkillAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Skill.Skill;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-63/RIC-176: sync end-to-end da familia skills com mongod + arquivos reais.
/// Prova: a direcao vem de catalog_families (skills = DbToFile), o dry-run so
/// planeja, o Apply faz a verdade (DB) sobrescrever o arquivo, o orfao do lado
/// nao-verdade vira pending-removal (a skill orfa sai no proprio Apply, porque skill nao se
/// cria em disco) e familia inativa/sem definicao e pulada.
///
/// <para>Desde a RIC-281 a familia projeta POR PROJETO em <c>.ai/&lt;slug&gt;/skills/</c> e nao
/// guarda baseline por item (conteudo derivado do banco): arquivo diferente do banco e
/// classificado como conflito e o banco vence, como na <c>mcp-config</c>.</para>
/// </summary>
[Collection("mongo")]
public class CatalogSyncServiceTests
{
  private const string ProjectSlug = "proj";

  private static readonly CatalogSyncScope Scope = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoFixture _fixture;
  private readonly MongoSkillRepository _repo;
  private readonly MongoProjectRepository _projects;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly CanonicalContentHasher _hasher = new();

  public CatalogSyncServiceTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<SkillAggregate>("skills");
    fixture.Reset<Domain.Aggregates.Project.Project>("projects");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _repo = new MongoSkillRepository(fixture.Database);
    _projects = new MongoProjectRepository(fixture.Database);
    _families = new MongoCatalogFamilyRepository(fixture.Database);
  }

  private CatalogSyncService BuildService(string root)
  {
    var store = new MongoCatalogSyncStore(_fixture.Database);
    var capabilities = new Infrastructure.Capabilities.ProjectCapabilityProfileResolver(
      _projects, NullLogger<Infrastructure.Capabilities.ProjectCapabilityProfileResolver>.Instance);
    var family = new SkillsCatalogSyncFamily(_repo, _projects, capabilities);
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
    return new CatalogSyncService(resolver, _hasher, store, _families,
      new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);
  }

  private async Task SeedDefinitionAsync(ESyncDirection direction = ESyncDirection.DbToFile, bool isActive = true)
  {
    await _projects.AddAsync(Domain.Aggregates.Project.Project.Create("Projeto", ProjectSlug, "d", Guid.NewGuid()));
    var definition = CatalogFamily.Create("skills", "Habilidades", direction, ESyncTrigger.Always, Guid.NewGuid());
    if (!isActive)
      definition.Deactivate(Guid.NewGuid());
    await _families.AddAsync(definition);
  }

  private static string NewRoot()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai", ProjectSlug, "skills"));
    return root;
  }

  [Fact]
  public async Task StatusInspectsCurrentFilesWithoutRunningSyncAndKeepsActualApplyTime()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      await SeedSkillWithBaseline("git", "conteudo", _hasher.ComputeHash("conteudo"));
      WriteSkill(root, "git", "conteudo");
      var store = new MongoCatalogSyncStore(_fixture.Database);
      var appliedAt = DateTime.UtcNow.Date.AddDays(-2);
      var apply = new CatalogSyncRunDocument { Id = Guid.NewGuid(), UserId = Scope.UserId, ProjectId = Scope.ProjectId,
        ExecutedBy = Scope.UserId, Mode = ECatalogSyncMode.Apply, StartedAt = appliedAt.AddMinutes(-1) };
      await store.StartRunAsync(apply);
      await store.CompleteRunAsync(apply.Id, [], appliedAt);
      var dry = new CatalogSyncRunDocument { Id = Guid.NewGuid(), UserId = Scope.UserId, ProjectId = Scope.ProjectId,
        ExecutedBy = Scope.UserId, Mode = ECatalogSyncMode.DryRun, StartedAt = appliedAt.AddDays(1) };
      await store.StartRunAsync(dry);
      await store.CompleteRunAsync(dry.Id, [], appliedAt.AddDays(1));
      var service = BuildService(root);
      var aligned = await service.GetStatusAsync(Scope);
      Assert.Equal(0, Assert.Single(aligned.Families).DriftCount);
      WriteSkill(root, "git", "alterado em disco");
      var pending = await service.GetStatusAsync(Scope);
      Assert.Equal(1, Assert.Single(pending.Families).DriftCount);
      Assert.Equal(appliedAt, pending.LastSynchronizedAt);
      Assert.True(pending.LastScannedAt > appliedAt);
      Assert.Equal("alterado em disco", await File.ReadAllTextAsync(SkillPath(root, "git")));
      Assert.Equal(2, (await store.RecentRunsAsync(100)).Count);
      Assert.Null((await store.GetStateAsync(Scope)).LastSyncAt);
      Assert.Null((await service.GetStatusAsync(Scope with { UserId = Guid.NewGuid() })).LastSynchronizedAt);
    }
    finally { Directory.Delete(root, recursive: true); }
  }

  private static string SkillPath(string root, string slug)
    => Path.Combine(root, ".ai", ProjectSlug, "skills", slug, "SKILL.md");

  private static void WriteSkill(string root, string slug, string content)
  {
    var dir = Path.Combine(root, ".ai", ProjectSlug, "skills", slug);
    Directory.CreateDirectory(dir);
    File.WriteAllText(Path.Combine(dir, "SKILL.md"), content);
  }

  private async Task<SkillAggregate> SeedSkillWithBaseline(string slug, string content, string baselineHash)
  {
    var skill = SkillAggregate.Create(slug, "desc", ESkillCategory.VCS, Guid.NewGuid(), content: content);
    skill.SetProvenance(new CatalogProvenance($".ai/{ProjectSlug}/skills/{slug}/SKILL.md", baselineHash, DateTime.UtcNow, ECatalogOrigin.File));
    await _repo.AddAsync(skill);
    return skill;
  }

  [Fact]
  public async Task DryRun_FileDiffersFromDb_PlansExport_WithoutWriting()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var v1 = "skill body v1";
      var skill = await SeedSkillWithBaseline("git", v1, _hasher.ComputeHash(v1));
      WriteSkill(root, "git", "skill body v2");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.DryRun, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.Conflict, item.Kind);
      Assert.Equal("export", item.Action);
      var after = await _repo.GetByIdAsync(skill.Id);
      Assert.Equal(v1, after!.Content);
      Assert.Equal("skill body v2", File.ReadAllText(SkillPath(root, "git")));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_FileChanged_DbWins_RewritesFile()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var v1 = "skill body v1";
      var skill = await SeedSkillWithBaseline("git", v1, _hasher.ComputeHash(v1));
      WriteSkill(root, "git", "skill body v2 changed");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      Assert.Equal("export", Assert.Single(result.Items).Action);
      Assert.Equal(v1, File.ReadAllText(SkillPath(root, "git")));
      var after = await _repo.GetByIdAsync(skill.Id);
      Assert.Equal(v1, after!.Content);
      Assert.Equal(_hasher.ComputeHash(v1), after.Provenance!.ContentHash);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_Conflict_DbWins()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var baseHash = _hasher.ComputeHash("base");
      var skill = await SeedSkillWithBaseline("git", "db changed", baseHash);
      WriteSkill(root, "git", "file changed");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.Conflict, item.Kind);
      Assert.Equal("export", item.Action);
      Assert.Equal("db changed", File.ReadAllText(SkillPath(root, "git")));
      var after = await _repo.GetByIdAsync(skill.Id);
      Assert.Equal("db changed", after!.Content);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>Pasta de skill sem skill no banco e resto de skill apagada no Portal (skill nao se
  /// cria em disco): sai no proprio Apply, e o banco nao ganha nada a partir dela.</summary>
  [Fact]
  public async Task Apply_SkillOrfa_SaiNoProprioApply()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      WriteSkill(root, "orphan-file", "file only content");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.NewInFile, item.Kind);
      Assert.Equal("pruned", item.Action);
      Assert.Empty(await _repo.FindAsync(new AllSkillsSpecification()));
      Assert.False(Directory.Exists(Path.GetDirectoryName(SkillPath(root, "orphan-file"))));
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>Anexo novo no banco com o SKILL.md igual: antes nao divergia e o anexo nunca
  /// descia. Agora o anexo entra na comparacao, o item diverge e o Apply grava a skill inteira.</summary>
  [Fact]
  public async Task Apply_AnexoQueFaltaNoDisco_DivergeEEGravado()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var skill = SkillAggregate.Create("tdn", "desc", ESkillCategory.VCS, Guid.NewGuid(), content: "corpo");
      skill.ReplaceAttachments([new Domain.Aggregates.Skill.SkillAttachment("template.md", "# {conteudo}")]);
      await _repo.AddAsync(skill);
      WriteSkill(root, "tdn", "corpo");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      Assert.NotEqual(ECatalogDriftKind.Unchanged, Assert.Single(result.Items).Kind);
      var anexo = Path.Combine(Path.GetDirectoryName(SkillPath(root, "tdn"))!, "template.md");
      Assert.Equal("# {conteudo}", File.ReadAllText(anexo));

      var again = await BuildService(root).RunAsync(ECatalogSyncMode.DryRun, Guid.NewGuid(), Scope);
      Assert.Equal(ECatalogDriftKind.Unchanged, Assert.Single(again.Items).Kind);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>A regra geral nao mudou: familia que nao declara RemovesOrphansOnApply guarda o
  /// orfao como pendencia no Apply, porque ali um arquivo sem banco pode ser trabalho novo.</summary>
  [Fact]
  public async Task Apply_FamiliaQueNaoRemoveOrfao_DeixaPendente()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var family = new OrphanFamily();
      var store = new MongoCatalogSyncStore(_fixture.Database);
      var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
      var service = new CatalogSyncService(resolver, _hasher, store, _families,
        new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);

      var result = await service.RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      Assert.Equal("pending-removal", Assert.Single(result.Items).Action);
      Assert.Equal(0, family.Removed);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task InactiveFamily_IsSkipped()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync(isActive: false);
      WriteSkill(root, "git", "content");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      Assert.Empty(result.Items);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task MissingDefinition_IsSkipped()
  {
    var root = NewRoot();
    try
    {
      WriteSkill(root, "git", "content");

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      Assert.Empty(result.Items);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Prune_RemovesOrphanFile_DryRunNever()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      WriteSkill(root, "orphan-file", "file only content");

      var planned = await BuildService(root).RunAsync(ECatalogSyncMode.DryRun, Guid.NewGuid(), Scope);
      Assert.Equal("pending-removal", Assert.Single(planned.Items).Action);
      Assert.True(File.Exists(SkillPath(root, "orphan-file")));

      var pruned = await BuildService(root).RunAsync(ECatalogSyncMode.Prune, Guid.NewGuid(), Scope);

      Assert.Equal("pruned", Assert.Single(pruned.Items).Action);
      Assert.False(File.Exists(SkillPath(root, "orphan-file")));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task DirectionFilter_SkipsFamiliesOfOtherDirection()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync(ESyncDirection.DbToFile);
      WriteSkill(root, "git", "content");

      var result = await BuildService(root)
        .RunAsync(ECatalogSyncMode.DryRun, Guid.NewGuid(), Scope, ESyncDirection.FileToDb);

      Assert.Empty(result.Items);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task InterruptedRun_StaysOpen_WithNullFinishedAt()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var store = new MongoCatalogSyncStore(_fixture.Database);
      var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
      var service = new CatalogSyncService(resolver, _hasher, store, _families,
        new ICatalogSyncFamily[] { new ThrowingFamily() }, NullLogger<CatalogSyncService>.Instance);

      await Assert.ThrowsAsync<InvalidOperationException>(
        () => service.RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope));

      var open = Assert.Single(await store.RecentRunsAsync(1));
      Assert.Null(open.FinishedAt);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>Familia com um orfao so no disco e sem RemovesOrphansOnApply (o padrao).</summary>
  private sealed class OrphanFamily : ICatalogSyncFamily
  {
    public int Removed { get; private set; }

    public string Family => "skills";

    public Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
      => Task.FromResult<IReadOnlyList<CatalogSyncItem>>(
        [new CatalogSyncItem { Family = Family, Key = "novo", SourcePath = "novo.md", FileContent = "trabalho novo" }]);

    public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
    {
      Removed++;
      return Task.FromResult(true);
    }
  }

  private sealed class ThrowingFamily : ICatalogSyncFamily
  {
    public string Family => "skills";

    public Task<IReadOnlyList<CatalogSyncItem>> ScanAsync(string repoRoot, CatalogSyncScope scope, CatalogSyncActivityContext? activity, CancellationToken ct = default)
      => throw new InvalidOperationException("scan quebrado de proposito");

    public Task<bool> ImportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> ExportAsync(CatalogSyncItem item, string repoRoot, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> AdoptBaselineAsync(CatalogSyncItem item, Guid actor, CancellationToken ct = default)
      => Task.FromResult(false);

    public Task<bool> RemoveOrphanAsync(CatalogSyncItem item, string repoRoot, CancellationToken ct = default)
      => Task.FromResult(false);
  }
}
