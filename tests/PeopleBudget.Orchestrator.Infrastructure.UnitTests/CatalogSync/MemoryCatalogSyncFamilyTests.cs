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
using MemoryAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Memory.Memory;
using ProjectAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;
using PeopleBudget.Orchestrator.Infrastructure.Configuration;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

/// <summary>
/// RIC-80/RIC-176/RIC-191: sync end-to-end da familia memory com mongod + arquivos
/// reais. Arquivo canonico em data/&lt;slug&gt;/memory (um diretorio por projeto).
/// Direcao declarada em catalog_families = FileToDb (o agente escreve memoria em
/// disco; o banco e projecao): o arquivo vence toda divergencia no Apply e o doc
/// orfao no banco vira pending-removal (nunca removido automaticamente).
/// MEMORY.md e excluido do scan e regenerado do DB apos import.
/// </summary>
[Collection("mongo")]
public class MemoryCatalogSyncFamilyTests
{
  private const string ProjectSlug = "hr-peoplebudget";
  private static readonly CatalogSyncScope Scope = new(Guid.NewGuid(), Guid.NewGuid());

  private readonly MongoFixture _fixture;
  private readonly MongoMemoryRepository _repo;
  private readonly MongoCatalogFamilyRepository _families;
  private readonly MongoProjectRepository _projects;
  private readonly CanonicalContentHasher _hasher = new();

  public MemoryCatalogSyncFamilyTests(MongoFixture fixture)
  {
    _fixture = fixture;
    fixture.Reset<MemoryAggregate>("memories");
    fixture.Reset<CatalogFamily>("catalog_families");
    fixture.Reset<ProjectAggregate>("projects");
    fixture.Reset<CatalogSyncStateDocument>("catalog_sync_state");
    fixture.Reset<CatalogSyncRunDocument>("catalog_sync_runs");
    _repo = new MongoMemoryRepository(fixture.Database);
    _families = new MongoCatalogFamilyRepository(fixture.Database);
    _projects = new MongoProjectRepository(fixture.Database);
  }

  private CatalogSyncService BuildService(string root)
  {
    var store = new MongoCatalogSyncStore(_fixture.Database);
    var family = new MemoryCatalogSyncFamily(_repo, new MemoryIndexWriter(_repo, _hasher), _projects);
    var resolver = new RepoRootResolver(Options.Create(new CatalogSyncSettings { RepoRoot = root }));
    return new CatalogSyncService(resolver, _hasher, store, _families,
      new ICatalogSyncFamily[] { family }, NullLogger<CatalogSyncService>.Instance);
  }

  private async Task SeedDefinitionAsync()
  {
    await _families.AddAsync(
      CatalogFamily.Create("memory", "Memorias", ESyncDirection.FileToDb, ESyncTrigger.Always, Guid.NewGuid()));
    await _projects.AddAsync(
      ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid()));
  }

  private static string NewRoot()
  {
    var root = Directory.CreateTempSubdirectory().FullName;
    Directory.CreateDirectory(Path.Combine(root, ".ai"));
    Directory.CreateDirectory(Path.Combine(root, "data", ProjectSlug, "memory"));
    return root;
  }

  private static string MemPath(string root, string name) => Path.Combine(root, "data", ProjectSlug, "memory", $"{name}.md");
  private static void WriteMemory(string root, string name, string content) => File.WriteAllText(MemPath(root, name), content);

  private static string BuildMd(string name, string type, string body)
    => $"---\nname: {name}\ndescription: \"{name} desc\"\nmetadata: \n  node_type: memory\n  type: {type}\n---\n\n{body}\n";

  private async Task<MemoryAggregate> SeedMemoryWithBaseline(string name, string content, string baselineHash)
  {
    var memory = MemoryAggregate.Create(name, content, EMemoryType.Project, $"{name} desc");
    memory.SetProvenance(new CatalogProvenance($"data/{ProjectSlug}/memory/{name}.md", baselineHash, DateTime.UtcNow, ECatalogOrigin.File));
    await _repo.AddAsync(memory);
    return memory;
  }

  /// <summary>
  /// Memoria que so existe no banco e enumerada no diretorio do PROJETO (RIC-231).
  ///
  /// Antes o orfao ganhava o caminho inventado <c>data/memory/&lt;name&gt;.md</c>, sem slug —
  /// um lugar que o proprio parser da familia nao reconhece e que o MEMORY.md nunca indexa.
  /// </summary>
  [Fact]
  public async Task Scan_OrfaoSoNoBanco_ShouldUsarODiretorioDoProjeto()
  {
    var root = NewRoot();
    try
    {
      var project = await SeedProjectAsync();
      var memory = MemoryAggregate.Create("orfa-sem-arquivo", "corpo", EMemoryType.Project, "desc");
      memory.AssignProject(project);
      await _repo.AddAsync(memory);

      var items = await NewFamily().ScanAsync(root, Scope, activity: null);

      var item = Assert.Single(items);
      Assert.Equal($"data/{ProjectSlug}/memory/orfa-sem-arquivo.md", item.SourcePath);
      Assert.Equal($"{ProjectSlug}/orfa-sem-arquivo", item.Key);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>
  /// O ciclo que perpetuava o defeito: proveniencia gravada fora do formato canonico nao
  /// pode ser respeitada, senao o caminho errado se reescreve a cada execucao (RIC-231).
  /// </summary>
  [Fact]
  public async Task Scan_ProveniencaForaDoFormato_ShouldSerIgnorada()
  {
    var root = NewRoot();
    try
    {
      var project = await SeedProjectAsync();
      var memory = MemoryAggregate.Create("proveniencia-ruim", "corpo", EMemoryType.Project, "desc");
      memory.AssignProject(project);
      memory.SetProvenance(new CatalogProvenance(
        "data/memory/proveniencia-ruim.md", "hash", DateTime.UtcNow, ECatalogOrigin.File));
      await _repo.AddAsync(memory);

      var items = await NewFamily().ScanAsync(root, Scope, activity: null);

      Assert.Equal($"data/{ProjectSlug}/memory/proveniencia-ruim.md", Assert.Single(items).SourcePath);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>
  /// Proveniencia ja canonica e preservada: um arquivo legitimamente fora do nome padrao
  /// (renomeado, por exemplo) nao pode ser reapontado por este calculo.
  /// </summary>
  [Fact]
  public async Task Scan_ProveniencaCanonica_ShouldSerPreservada()
  {
    var root = NewRoot();
    try
    {
      var project = await SeedProjectAsync();
      var memory = MemoryAggregate.Create("nome-no-banco", "corpo", EMemoryType.Project, "desc");
      memory.AssignProject(project);
      memory.SetProvenance(new CatalogProvenance(
        $"data/{ProjectSlug}/memory/nome-no-arquivo.md", "hash", DateTime.UtcNow, ECatalogOrigin.File));
      await _repo.AddAsync(memory);

      var items = await NewFamily().ScanAsync(root, Scope, activity: null);

      Assert.Equal($"data/{ProjectSlug}/memory/nome-no-arquivo.md", Assert.Single(items).SourcePath);
    }
    finally { Directory.Delete(root, true); }
  }

  /// <summary>
  /// Sem projeto resolvivel a memoria continua ENUMERADA — se sumisse do scan, deixaria de
  /// ser detectada como orfa e nunca mais poderia ser podada — mas nao vira arquivo: o
  /// export recusa qualquer caminho fora de data/&lt;slug&gt;/memory (RIC-231).
  /// </summary>
  [Fact]
  public async Task Export_ForaDoDiretorioDoProjeto_ShouldSerRecusado()
  {
    var root = NewRoot();
    try
    {
      await SeedProjectAsync();
      await _repo.AddAsync(MemoryAggregate.Create("sem-dono", "corpo", EMemoryType.Project, "desc"));

      var item = Assert.Single(await NewFamily().ScanAsync(root, Scope, activity: null));
      Assert.Equal("data/memory/sem-dono.md", item.SourcePath);

      item.DbHash = "hash";
      var exported = await NewFamily().ExportAsync(item, root, Guid.NewGuid());

      Assert.False(exported);
      Assert.False(File.Exists(Path.Combine(root, "data", "memory", "sem-dono.md")));
    }
    finally { Directory.Delete(root, true); }
  }

  private MemoryCatalogSyncFamily NewFamily()
    => new(_repo, new MemoryIndexWriter(_repo, _hasher), _projects);

  private async Task<Guid> SeedProjectAsync()
  {
    var project = ProjectAggregate.Create("HR PeopleBudget", ProjectSlug, "projeto de teste", Guid.NewGuid());
    await _projects.AddAsync(project);
    return project.Id.Value;
  }

  [Fact]
  public async Task Apply_NewInFile_ImportsToDb_AndRegeneratesIndex()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var md = BuildMd("catalog-sync-ric63", "project", "corpo");
      WriteMemory(root, "catalog-sync-ric63", md);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.NewInFile, item.Kind);
      Assert.Equal("import", item.Action);

      var saved = Assert.Single(await _repo.FindAsync(new AllMemoriesSpecification()));
      Assert.Equal("catalog-sync-ric63", saved.Name);
      Assert.Equal(md, saved.Content);
      Assert.Equal(EMemoryType.Project, saved.Type);
      Assert.Equal(_hasher.ComputeHash(md), saved.Provenance!.ContentHash);
      Assert.True(File.Exists(Path.Combine(root, "data", ProjectSlug, "memory", "MEMORY.md")));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_FileChanged_ImportsUpdate()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var v1 = BuildMd("m", "project", "v1");
      var memory = await SeedMemoryWithBaseline("m", v1, _hasher.ComputeHash(v1));
      var v2 = BuildMd("m", "feedback", "v2 changed");
      WriteMemory(root, "m", v2);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.FileChanged, item.Kind);
      Assert.Equal("import", item.Action);
      var after = await _repo.GetByIdAsync(memory.Id);
      Assert.Equal(v2, after!.Content);
      Assert.Equal(EMemoryType.Feedback, after.Type);
      Assert.Equal(_hasher.ComputeHash(v2), after.Provenance!.ContentHash);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_Conflict_FileWins_ImportsFile()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var baseHash = _hasher.ComputeHash("base");
      var fileContent = BuildMd("m", "user", "file content");
      var memory = await SeedMemoryWithBaseline("m", BuildMd("m", "user", "db content"), baseHash);
      WriteMemory(root, "m", fileContent);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.Conflict, item.Kind);
      Assert.Equal("import", item.Action);
      Assert.Equal(fileContent, File.ReadAllText(MemPath(root, "m")));
      var after = await _repo.GetByIdAsync(memory.Id);
      Assert.Equal(fileContent, after!.Content);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_DbChanged_FileWins_RevertsDb()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var fileContent = BuildMd("m", "project", "same as baseline");
      var baseHash = _hasher.ComputeHash(fileContent);
      var memory = await SeedMemoryWithBaseline("m", BuildMd("m", "project", "db changed"), baseHash);
      WriteMemory(root, "m", fileContent);

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.DbChanged, item.Kind);
      Assert.Equal("import", item.Action);
      var after = await _repo.GetByIdAsync(memory.Id);
      Assert.Equal(fileContent, after!.Content);
      Assert.Equal(fileContent, File.ReadAllText(MemPath(root, "m")));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Apply_OrphanInDb_IsPendingRemoval_DocKept()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var dbContent = BuildMd("m", "project", "db only");
      var memory = await SeedMemoryWithBaseline("m", dbContent, _hasher.ComputeHash(dbContent));

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal(ECatalogDriftKind.OrphanInDb, item.Kind);
      Assert.Equal("pending-removal", item.Action);
      Assert.False(File.Exists(MemPath(root, "m")));
      var after = await _repo.GetByIdAsync(memory.Id);
      Assert.Equal(dbContent, after!.Content);
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Prune_RemovesOrphanDoc_AfterExplicitCall()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var dbContent = BuildMd("m", "project", "db only");
      var memory = await SeedMemoryWithBaseline("m", dbContent, _hasher.ComputeHash(dbContent));

      await BuildService(root).RunAsync(ECatalogSyncMode.Apply, Guid.NewGuid(), Scope);
      Assert.NotNull(await _repo.GetByIdAsync(memory.Id));

      var pruned = await BuildService(root).RunAsync(ECatalogSyncMode.Prune, Guid.NewGuid(), Scope);

      Assert.Equal("pruned", Assert.Single(pruned.Items).Action);
      Assert.Null(await _repo.GetByIdAsync(memory.Id));
    }
    finally { Directory.Delete(root, true); }
  }

  [Fact]
  public async Task Scan_IgnoresMemoryIndexFile()
  {
    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      File.WriteAllText(Path.Combine(root, "data", ProjectSlug, "memory", "MEMORY.md"), "# Memory Index\n\n- x");
      WriteMemory(root, "real-memory", BuildMd("real-memory", "project", "corpo"));

      var result = await BuildService(root).RunAsync(ECatalogSyncMode.DryRun, Guid.NewGuid(), Scope);

      var item = Assert.Single(result.Items);
      Assert.Equal($"{ProjectSlug}/real-memory", item.Key);
      Assert.Equal(ECatalogDriftKind.NewInFile, item.Kind);
    }
    finally { Directory.Delete(root, true); }
  }
  /// <summary>
  /// RIC-252: nome de memoria e unico POR PROJETO, entao o Prune tem de casar (nome, projeto).
  ///
  /// <para>Antes o orfao era resolvido so pelo nome: com uma homonima em outro projeto, o
  /// primeiro doc que aparecesse era apagado — perda silenciosa no unico ponto desta familia
  /// que deleta. Este teste falha se a busca voltar a ignorar o projeto.</para>
  /// </summary>
  [Fact]
  public async Task Prune_RemovesOnlyTheHomonymOfTheOwningProject()
  {
    const string OtherSlug = "outro-projeto";
    const string Name = "memoria-homonima";

    var root = NewRoot();
    try
    {
      await SeedDefinitionAsync();
      var other = ProjectAggregate.Create("Outro", OtherSlug, "projeto vizinho", Guid.NewGuid());
      await _projects.AddAsync(other);

      var otherFolder = Path.Combine(root, "data", OtherSlug, "memory");
      Directory.CreateDirectory(otherFolder);
      var content = BuildMd(Name, "project", "corpo do vizinho");
      File.WriteAllText(Path.Combine(otherFolder, $"{Name}.md"), content);

      var hash = _hasher.ComputeHash(content);
      var survivor = MemoryAggregate.Create(Name, content, EMemoryType.Project, $"{Name} desc");
      survivor.AssignProject(other.Id.Value);
      survivor.SetProvenance(new CatalogProvenance(
        $"data/{OtherSlug}/memory/{Name}.md", hash, DateTime.UtcNow, ECatalogOrigin.File));
      await _repo.AddAsync(survivor);

      var orphan = await SeedMemoryWithBaseline(Name, content, hash);
      orphan.AssignProject((await _projects.GetBySlugAsync(ProjectSlug))!.Id.Value);
      await _repo.UpdateAsync(orphan);

      var pruned = await BuildService(root).RunAsync(ECatalogSyncMode.Prune, Guid.NewGuid(), Scope);

      Assert.Contains(pruned.Items, i => i.Key == $"{ProjectSlug}/{Name}" && i.Action == "pruned");
      Assert.Null(await _repo.GetByIdAsync(orphan.Id));
      Assert.NotNull(await _repo.GetByIdAsync(survivor.Id));
    }
    finally { Directory.Delete(root, true); }
  }
}
