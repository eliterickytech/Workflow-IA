using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

public class CatalogReadInspectionTests
{
  private static CatalogSyncScope Scope() => new(Guid.NewGuid(), Guid.NewGuid()) { ReadOnly = true };
  private static IReadOnlyList<CatalogSyncItem> Items(string text) => [new() { Family = "test", Key = "file", SourcePath = "file.md", FileContent = text, DbContent = "expected" }];

  [Fact]
  public async Task SameRequestReadsOnceButAnotherRequestSeesChangedContent()
  {
    var family = Substitute.For<ICatalogSyncFamily>(); family.Family.Returns("test");
    var text = "expected";
    family.ScanAsync(Arg.Any<string>(), Arg.Any<CatalogSyncScope>(), null, Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(Items(text)));
    var scope = Scope(); var inspection = new CatalogReadInspection(new CanonicalContentHasher());
    using var cycle = inspection.Begin();
    var reads = await Task.WhenAll(inspection.ScanAsync(family, "root", scope, default), inspection.ScanAsync(family, "root", scope, default));
    await family.Received(1).ScanAsync("root", scope, null, Arg.Any<CancellationToken>());
    Assert.Equal(reads[0][0].DbHash, reads[0][0].FileHash);
    text = "changed";
    var fresh = await new CatalogReadInspection(new CanonicalContentHasher()).ScanAsync(family, "root", scope, default);
    Assert.NotEqual(fresh[0].DbHash, fresh[0].FileHash);
    await family.Received(2).ScanAsync("root", scope, null, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task DoesNotShareBetweenUsersProjectsPermissionsRootsOrWrites()
  {
    var family = Substitute.For<ICatalogSyncFamily>(); family.Family.Returns("test");
    family.ScanAsync(Arg.Any<string>(), Arg.Any<CatalogSyncScope>(), null, Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(Items("expected")));
    var read = new CatalogReadInspection(new CanonicalContentHasher()); using var cycle = read.Begin(); var scope = Scope();
    await read.ScanAsync(family, "root", scope, default);
    await read.ScanAsync(family, "root", scope with { UserId = Guid.NewGuid() }, default);
    await read.ScanAsync(family, "root", scope with { ProjectId = Guid.NewGuid() }, default);
    await read.ScanAsync(family, "other", scope, default);
    await read.ScanAsync(family, "root", scope with { CapabilityProfile = UserCapabilityProfile.Empty }, default);
    await read.ScanAsync(family, "root", scope with { ReadOnly = false }, default);
    await read.ScanAsync(family, "root", scope with { ReadOnly = false }, default);
    await family.Received(7).ScanAsync(Arg.Any<string>(), Arg.Any<CatalogSyncScope>(), null, Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task FailedInspectionCanBeRetried()
  {
    var family = Substitute.For<ICatalogSyncFamily>(); family.Family.Returns("test"); var attempts = 0;
    family.ScanAsync(Arg.Any<string>(), Arg.Any<CatalogSyncScope>(), null, Arg.Any<CancellationToken>()).Returns(_ => ++attempts == 1 ? Task.FromException<IReadOnlyList<CatalogSyncItem>>(new IOException("temporary")) : Task.FromResult(Items("expected")));
    var read = new CatalogReadInspection(new CanonicalContentHasher()); using var cycle = read.Begin(); var scope = Scope();
    await Assert.ThrowsAsync<IOException>(() => read.ScanAsync(family, "root", scope, default));
    Assert.Single(await read.ScanAsync(family, "root", scope, default)); Assert.Equal(2, attempts);
  }

  [Fact]
  public async Task ANewCycleOnTheSameServiceReadsAgain()
  {
    var family = Substitute.For<ICatalogSyncFamily>(); family.Family.Returns("test");
    family.ScanAsync(Arg.Any<string>(), Arg.Any<CatalogSyncScope>(), null, Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(Items("expected")));
    var read = new CatalogReadInspection(new CanonicalContentHasher()); var scope = Scope();
    using (read.Begin()) { await read.ScanAsync(family, "root", scope, default); await read.ScanAsync(family, "root", scope, default); }
    using (read.Begin()) { await read.ScanAsync(family, "root", scope, default); }
    await family.Received(2).ScanAsync("root", scope, null, Arg.Any<CancellationToken>());
  }

  [Fact]
  public void ExcludedBinaryDirectoryIsPrunedBeforeRecursing()
  {
    var root = Path.Combine(Path.GetTempPath(), "pb-scan-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(root, "hooks", "bin", "deep"));
    try
    {
      File.WriteAllText(Path.Combine(root, "hooks", "run.ps1"), "owned");
      File.WriteAllText(Path.Combine(root, "hooks", "bin", "deep", "private.json"), "excluded");
      var visited = new List<string>();
      var files = CatalogFilesSyncFamily.EnumerateOwnedFiles(root, Path.Combine(root, "hooks"), path => { visited.Add(path); return path.StartsWith("hooks/bin/", StringComparison.OrdinalIgnoreCase); }).ToList();
      Assert.EndsWith("run.ps1", Assert.Single(files));
      Assert.DoesNotContain(visited, path => path.Contains("deep"));
    }
    finally { Directory.Delete(root, true); }
  }
}
