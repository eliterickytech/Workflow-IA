using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.Persistence.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.UnitTests.Persistence;
using Project = PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

[Collection("mongo")]
public sealed class LessonsLearnedCatalogSyncFamilyTests(MongoFixture fixture)
{
  [Fact]
  public async Task ImportsOnlyLessonsOfSelectedProjectWithoutChangingMemoryFilesOrDocuments()
  {
    var root = Path.Combine(Path.GetTempPath(), "lessons-sync-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    var projects = new MongoProjectRepository(fixture.Database);
    var definitions = new MongoCatalogFamilyRepository(fixture.Database);
    var files = new MongoCatalogFileRepository(fixture.Database);
    var a = Project.Create("A", "lesson-a-" + Guid.NewGuid().ToString("N"), "", Guid.Empty);
    var b = Project.Create("B", "lesson-b-" + Guid.NewGuid().ToString("N"), "", Guid.Empty);
    await projects.AddAsync(a); await projects.AddAsync(b);
    var definition = await definitions.GetByNameAsync("lessons-learned");
    if (definition is null) await definitions.AddAsync(CatalogFamily.Create("lessons-learned", "Licoes", ESyncDirection.FileToDb, ESyncTrigger.Always, Guid.Empty));
    var lessonPath = $"data/{a.Slug}/out/ISSUE-1/lessons-learned.md";
    foreach (var (path, content) in new[] { (lessonPath, "# Licao aprendida\nValidar o contrato antes de executar."),
      ($"data/{b.Slug}/out/ISSUE-2/lessons-learned.md", "outra licao"), ($"data/{a.Slug}/memory/operator.md", "memoria intocada") })
    {
      var absolute = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
      Directory.CreateDirectory(Path.GetDirectoryName(absolute)!); await File.WriteAllTextAsync(absolute, content);
    }
    var memories = new MongoMemoryRepository(fixture.Database);
    var memory = PeopleBudget.Orchestrator.Domain.Aggregates.Memory.Memory.Create("untouched-" + Guid.NewGuid().ToString("N"), "memoria preservada", EMemoryType.User);
    memory.AssignProject(a.Id.Value);
    await memories.AddAsync(memory);
    var family = new LessonsLearnedCatalogSyncFamily(files, projects, definitions, new CanonicalContentHasher());
    var items = await family.ScanAsync(root, new(Guid.NewGuid(), a.Id.Value) { AccessibleProjectIds = [a.Id.Value] }, null);
    var item = Assert.Single(items);
    Assert.Equal(lessonPath, item.Key);
    item.FileHash = new CanonicalContentHasher().ComputeHash(item.FileContent);
    Assert.True(await family.ImportAsync(item, root, Guid.Empty));
    var stored = await files.GetByNameAsync(lessonPath);
    Assert.NotNull(stored);
    Assert.Equal(a.Id.Value, stored.ProjectId);
    Assert.Equal("lessons-learned", stored.Category);
    Assert.Equal("memoria intocada", await File.ReadAllTextAsync(Path.Combine(root, $"data/{a.Slug}/memory/operator.md")));
    Assert.Equal("memoria preservada", (await memories.GetByIdAsync(memory.Id))!.Content);
  }

  [Fact]
  public async Task SynchronizesTwoCheckoutsAndPreservesDivergentEdits()
  {
    var root = Path.Combine(Path.GetTempPath(), "lesson-roundtrip-" + Guid.NewGuid().ToString("N"));
    var checkoutA = Path.Combine(root, "a");
    var checkoutB = Path.Combine(root, "b");
    var projects = new MongoProjectRepository(fixture.Database);
    var definitions = new MongoCatalogFamilyRepository(fixture.Database);
    var files = new MongoCatalogFileRepository(fixture.Database);
    var project = Project.Create("Shared", "shared-" + Guid.NewGuid().ToString("N"), "", Guid.Empty);
    await projects.AddAsync(project);
    var definition = await definitions.GetByNameAsync(LessonsLearnedCatalogSyncFamily.FamilyName);
    if (definition is null)
    {
      definition = CatalogFamily.Create(LessonsLearnedCatalogSyncFamily.FamilyName, "Licoes", ESyncDirection.Bidirectional, ESyncTrigger.Always, Guid.Empty);
      await definitions.AddAsync(definition);
    }
    else
    {
      definition.UpdateDefinition("Licoes", ESyncDirection.Bidirectional, ESyncTrigger.Always, Guid.Empty);
      await definitions.UpdateAsync(definition);
    }

    var hasher = new CanonicalContentHasher();
    var family = new LessonsLearnedCatalogSyncFamily(files, projects, definitions, hasher);
    var store = new MongoCatalogSyncStore(fixture.Database);
    CatalogSyncService ForCheckout(string checkout)
    {
      var resolver = Substitute.For<IRepoRootResolver>();
      resolver.Resolve().Returns(checkout);
      return new(resolver, hasher, store, definitions, [family], NullLogger<CatalogSyncService>.Instance);
    }

    var scopeA = new CatalogSyncScope(Guid.NewGuid(), project.Id.Value) { AccessibleProjectIds = [project.Id.Value] };
    var scopeB = new CatalogSyncScope(Guid.NewGuid(), project.Id.Value) { AccessibleProjectIds = [project.Id.Value] };
    var serviceA = ForCheckout(checkoutA);
    var serviceB = ForCheckout(checkoutB);
    var relative = $"data/{project.Slug}/out/ISSUE-1/lessons-learned.md";
    var pathA = Path.Combine(checkoutA, relative);
    var pathB = Path.Combine(checkoutB, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(pathA)!);
    try
    {
      await File.WriteAllTextAsync(pathA, "initial");
      Assert.Equal("import", Assert.Single((await serviceA.RunAsync(ECatalogSyncMode.Apply, scopeA.UserId, scopeA, ESyncDirection.FileToDb)).Items).Action);
      Assert.Empty((await serviceB.RunAsync(ECatalogSyncMode.Apply, scopeB.UserId, scopeB, ESyncDirection.FileToDb)).Items);
      await serviceB.RunAsync(ECatalogSyncMode.Prune, scopeB.UserId, scopeB);
      Assert.False(File.Exists(pathB));
      Assert.Equal("export", Assert.Single((await serviceB.RunAsync(ECatalogSyncMode.Apply, scopeB.UserId, scopeB)).Items).Action);
      Assert.Equal("initial", await File.ReadAllTextAsync(pathB));

      await File.WriteAllTextAsync(pathA, "updated by A");
      await serviceA.RunAsync(ECatalogSyncMode.Apply, scopeA.UserId, scopeA);
      await serviceB.RunAsync(ECatalogSyncMode.Apply, scopeB.UserId, scopeB);
      Assert.Equal("updated by A", await File.ReadAllTextAsync(pathB));

      await File.WriteAllTextAsync(pathA, "next update by A");
      await File.WriteAllTextAsync(pathB, "local edit by B");
      await serviceA.RunAsync(ECatalogSyncMode.Apply, scopeA.UserId, scopeA);
      Assert.Equal("conflict", Assert.Single((await serviceB.RunAsync(ECatalogSyncMode.Apply, scopeB.UserId, scopeB)).Items).Action);
      Assert.Equal("local edit by B", await File.ReadAllTextAsync(pathB));
      Assert.Equal("next update by A", (await files.GetByNameAsync(relative))!.Content);
    }
    finally
    {
      Directory.Delete(root, recursive: true);
    }
  }
}
