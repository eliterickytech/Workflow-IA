using System.Text.Json;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.CatalogSync;

public sealed class KiroSessionHookSyncTests : IDisposable
{
  private readonly string _root = Directory.CreateTempSubdirectory("kiro-sync-").FullName;
  private readonly UserHarnessCatalog _catalog = new(SeedResources.ReadResourceText("harness-profile:default.json"));

  [Fact]
  public void BuildsWorkspaceWithTheCentralizerFirstAndHooksOutsideRepositories()
  {
    var home = Directory.CreateDirectory(Path.Combine(_root, "user")).FullName;
    var repo = Directory.CreateDirectory(Path.Combine(_root, "repo")).FullName;
    var frontend = Directory.CreateDirectory(Path.Combine(_root, "frontend")).FullName;
    var dll = Path.Combine(home, "ma-hooks.dll");
    var files = KiroIdeWorkspace.Build(home, new(repo, "peoplebudget", "http://localhost:6678/mcp"), dll,
      _catalog, [("Frontend", frontend), ("Duplicate centralizer", repo)]).ToDictionary();
    var workspace = KiroIdeWorkspace.WorkspaceFile(home, "peoplebudget");
    using var config = JsonDocument.Parse(files[workspace]);
    var folders = config.RootElement.GetProperty("folders").EnumerateArray()
      .Select(folder => folder.GetProperty("path").GetString()).ToArray();
    Assert.Equal(new[] { repo, frontend, "harness-root" }, folders);
    Assert.Equal(6, files.Count);
    var managedRoot = Path.Combine(Path.GetDirectoryName(workspace)!, folders[^1]!);
    foreach (var (path, eventName) in KiroHookConfigRenderer.Targets)
    {
      using var hooks = JsonDocument.Parse(files[Path.Combine(managedRoot, path)]);
      var hook = Assert.Single(hooks.RootElement.GetProperty("hooks").EnumerateArray());
      Assert.Equal(eventName, hook.GetProperty("trigger").GetString());
      Assert.Equal(UserHarnessInstaller.Command(dll, "kiro", "kiro-event " + eventName + " ide-workspace"),
        hook.GetProperty("action").GetProperty("command").GetString());
    }
    Assert.False(Directory.Exists(Path.Combine(repo, ".kiro")));
    Assert.False(Directory.Exists(Path.Combine(frontend, ".kiro")));
  }

  [Fact]
  public async Task BacksUpAndRemovesManagedHooksFromTheCheckoutAndPreservesPersonalHooks()
  {
    var repo = Directory.CreateDirectory(Path.Combine(_root, "repo")).FullName;
    var managed = Path.Combine(repo, KiroHookConfigRenderer.SessionStartPath);
    Directory.CreateDirectory(Path.GetDirectoryName(managed)!);
    var personal = Path.Combine(repo, ".kiro/hooks/personal.json");
    const string command = "dotnet \".ai/hooks/bin/ma-hooks.dll\" kiro-event SessionStart";
    await File.WriteAllTextAsync(managed, KiroHookConfigRenderer.Render(_catalog, "SessionStart", command));
    await File.WriteAllTextAsync(personal, "{}");
    var backup = new UserHarnessBackup(Path.Combine(_root, "profile"));

    await KiroIdeWorkspace.RemoveWorkspaceCopiesAsync(repo, backup, CancellationToken.None);

    Assert.False(File.Exists(managed));
    Assert.True(File.Exists(personal));
    Assert.Single(Directory.GetFiles(Assert.Single(backup.Paths), Path.GetFileName(managed), SearchOption.AllDirectories));
  }

  public void Dispose() => Directory.Delete(_root, true);
}
