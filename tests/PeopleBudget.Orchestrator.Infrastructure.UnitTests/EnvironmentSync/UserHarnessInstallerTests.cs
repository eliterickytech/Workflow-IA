using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;
using PeopleBudget.Orchestrator.Shared.Auth;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.EnvironmentSync;

public sealed class UserHarnessInstallerTests : IDisposable
{
  private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("workflow-ai-profile-");
  private const string Gateway = "http://localhost:6678/mcp";
  private string Home => Path.Combine(_root.FullName, "user");
  private string Repository => Path.Combine(_root.FullName, "another directory", "source");
  private string Published => Path.Combine(Repository, ".ai", "hooks", "bin");
  private string VsCode => Path.Combine(Home, "Code", "User");
  private readonly UserHarnessCatalog _catalog = new(SeedResources.ReadResourceText("harness-profile:default.json"));
  private Dictionary<string, string> CatalogFiles() => _catalog.Files().ToDictionary();

  [Fact]
  public void MaterializesProjectSkillsBeforeInstallingTheUserProfile()
  {
    var keys = EnvironmentSyncCatalog.Definitions.Select(process => process.Key).ToList();
    var profile = keys.IndexOf(EnvironmentSyncCatalog.McpConfig);
    Assert.InRange(keys.IndexOf(EnvironmentSyncCatalog.SkillsCatalog), 0, profile - 1);

  }

  [Fact]
  public async Task InstallsForEveryClientWithoutEmbeddingTheRepositoryAndPreservesPersonalEntries()
  {
    Prepare();
    var alternate = Path.Combine(Home, "codex-profile");
    Write(Path.Combine(alternate, "hooks.json"),
      """{"hooks":{"SessionStart":[{"hooks":[{"type":"command","command":"personal"}]}]},"note":"keep"}""");
    Write(Path.Combine(alternate, "config.toml"), "model = \"custom-model\"\n");
    var installer = new UserHarnessInstaller(Home, VsCode, key => key == "CODEX_HOME" ? alternate : null);
    var profile = new InstalledHarnessProfile(Repository, "peoplebudget", Gateway);
    await installer.InstallAsync(profile, Published, _catalog, CatalogFiles(), CancellationToken.None);
    await installer.InstallAsync(profile, Published, _catalog, CatalogFiles(), CancellationToken.None);

    var codex = Read(Path.Combine(alternate, "hooks.json"));
    Assert.Equal("keep", codex["note"]!.GetValue<string>());
    var startup = Assert.IsType<JsonArray>(codex["hooks"]!["SessionStart"]);
    Assert.Equal(2, startup.Count);
    Assert.Equal("personal", startup[0]!["hooks"]![0]!["command"]!.GetValue<string>());
    Assert.Contains("global codex SessionStart", startup[1]!["hooks"]![0]!["command"]!.GetValue<string>());
    var toml = File.ReadAllText(Path.Combine(alternate, "config.toml"));
    Assert.Contains("model = \"custom-model\"", toml);
    Assert.Single(toml.Split('\n').Where(line => line == "[mcp_servers.peoplebudget]"));

    foreach (var (relative, key, client) in new[]
    {
      (".claude.json", "mcpServers", "claude"),
      (".gemini/settings.json", "mcpServers", "gemini"),
      (".copilot/mcp-config.json", "mcpServers", "copilot"),
      ("Code/User/mcp.json", "servers", "copilot"),
      (".kiro/settings/mcp.json", "mcpServers", "kiro")
    })
    {
      var server = Read(Path.Combine(Home, relative))[key]!["peoplebudget"]!;
      Assert.Equal("dotnet", server["command"]!.GetValue<string>());
      var args = server["args"]!.AsArray().Select(arg => arg!.GetValue<string>()).ToArray();
      Assert.DoesNotContain(Repository, args[0], StringComparison.OrdinalIgnoreCase);
      Assert.True(File.Exists(args[0]));
      Assert.Equal(new[] { "global", client, "mcp-proxy" }, args[1..]);
    }
    Assert.Equal(profile, InstalledHarnessProfile.Read(Home));
    Assert.Equal(5, Read(Path.Combine(Home, ".kiro/hooks/workflow-ai.json"))["hooks"]!.AsArray().Count);
  }

  [Fact]
  public async Task ConflictingServersAreBackedUpAndReplacedWithoutChangingOtherEntries()
  {
    Prepare();
    var path = Path.Combine(Home, ".gemini/settings.json");
    const string personal = """{"mcpServers":{"peoplebudget":{"command":"custom"},"other":{"command":"keep"}}}""";
    Write(path, personal);
    Write(Path.Combine(Home, ".gemini/personal.md"), "Gemini personal");
    var codexPath = Path.Combine(Home, ".codex/config.toml");
    const string codex = """
      model = "custom"
      [mcp_servers."peoplebudget"]
      command = "custom"
      [mcp_servers.peoplebudget.env]
      private_setting = "custom"
      [mcp_servers.other]
      command = "keep"
      """;
    Write(codexPath, codex);
    Write(Path.Combine(Home, ".codex/personal.md"), "Codex personal");
    var installer = new UserHarnessInstaller(Home, VsCode);

    var profile = new InstalledHarnessProfile(Repository, "peoplebudget", Gateway);
    var backup = Assert.Single(await installer.InstallAsync(profile, Published, _catalog, CatalogFiles(), CancellationToken.None));

    Assert.Equal(personal, ReadBackup(backup, "settings.json"));
    Assert.Equal(codex, ReadBackup(backup, "config.toml"));
    var notes = Directory.EnumerateFiles(backup, "personal.md", SearchOption.AllDirectories)
      .Select(File.ReadAllText).Order().ToArray();
    Assert.Equal(new[] { "Codex personal", "Gemini personal" }, notes);
    Assert.Equal("dotnet", Read(path)["mcpServers"]!["peoplebudget"]!["command"]!.GetValue<string>());
    Assert.Equal("keep", Read(path)["mcpServers"]!["other"]!["command"]!.GetValue<string>());
    var codexUpdated = File.ReadAllText(codexPath);
    Assert.Contains("[mcp_servers.other]", codexUpdated);
    Assert.Contains("[mcp_servers.peoplebudget]", codexUpdated);
    Assert.DoesNotContain("private_setting", codexUpdated);
    Assert.Equal(profile, InstalledHarnessProfile.Read(Home));
    Assert.Empty(await installer.InstallAsync(profile, Published, _catalog, CatalogFiles(), CancellationToken.None));
  }

  [Fact]
  public async Task FailedBackupKeepsTheExistingConfiguration()
  {
    Prepare();
    var configuration = Path.Combine(Home, ".gemini/settings.json");
    const string original = """{"mcpServers":{"peoplebudget":{"command":"custom"}}}""";
    Write(configuration, original);
    Write(Path.Combine(InstalledHarnessProfile.DirectoryFor(Home), "backups"), "not a directory");
    var installer = new UserHarnessInstaller(Home, VsCode);

    await Assert.ThrowsAnyAsync<IOException>(() => installer.InstallAsync(
      new(Repository, "peoplebudget", Gateway), Published, _catalog, CatalogFiles(), CancellationToken.None));

    Assert.Equal(original, File.ReadAllText(configuration));
    Assert.Null(InstalledHarnessProfile.Read(Home));
  }

  [Fact]
  public async Task RemovesManagedWorkspaceServerAndPreservesOtherServers()
  {
    Prepare();
    var path = Path.Combine(Repository, ".kiro/settings/mcp.json");
    Write(path, """
      {"mcpServers":{"peoplebudget":{"command":"dotnet","args":[".ai/hooks/bin/ma-hooks.dll","mcp-proxy"]},
      "personal":{"command":"local"}}}
      """);
    await new UserHarnessInstaller(Home, null)
      .RemoveWorkspaceMcpAsync(Repository, Gateway, CancellationToken.None);
    var servers = Read(path)["mcpServers"]!;
    Assert.Null(servers["peoplebudget"]);
    Assert.Equal("local", servers["personal"]!["command"]!.GetValue<string>());
  }

  [Fact]
  public async Task InstallsTheCatalogAndNativeSkillsWithoutClientDirectoriesInTheCheckout()
  {
    Prepare();
    var alternateGemini = Path.Combine(Home, "gemini-profile");
    var projectFiles = CatalogFiles();
    projectFiles[".claude/skills/review/SKILL.md"] = "# Claude";
    projectFiles[".claude/skills/review/examples/input.md"] = "# Example";
    projectFiles[".gemini/skills/gemini-only/SKILL.md"] = "# Gemini";
    projectFiles[".agents/skills/common/SKILL.md"] = "# Common";
    projectFiles[".github/skills/copilot-only/SKILL.md"] = "# Copilot";
    projectFiles[".kiro/skills/kiro-only/SKILL.md"] = "# Kiro";
    var instructions = Path.Combine(Home, ".copilot", "copilot-instructions.md");
    Write(instructions, "Personal instructions.");
    var installer = new UserHarnessInstaller(Home, VsCode,
      key => key == "GEMINI_CLI_HOME" ? alternateGemini : null);
    var conflicts = await installer.InstallAsync(new(Repository, "peoplebudget", Gateway),
      Published, _catalog, projectFiles, CancellationToken.None);

    Assert.Equal("Personal instructions.", ReadBackup(Assert.Single(conflicts), "copilot-instructions.md"));
    var project = Path.Combine(InstalledHarnessProfile.DirectoryFor(Home), "projects", "peoplebudget");
    foreach (var (file, content) in projectFiles)
      Assert.Equal(content, File.ReadAllText(Path.Combine(project, file)));
    foreach (var client in new[] { ".claude", ".codex", ".gemini", ".github", ".kiro", ".agents" })
      Assert.False(Directory.Exists(Path.Combine(Repository, client)));
    Assert.True(File.Exists(Path.Combine(project, ".codex/hooks.json")));
    Assert.True(File.Exists(Path.Combine(project, ".gemini/settings.json")));
    Assert.True(File.Exists(Path.Combine(project, ".github/hooks/ma-hooks.json")));
    Assert.True(File.Exists(Path.Combine(project, ".kiro/hooks/workflow-ai.json")));
    Assert.False(File.Exists(Path.Combine(Home, ".claude/worktrees/feature/notes.md")));
    Assert.Null(Read(Path.Combine(Home, ".claude/settings.json"))["permissions"]);
    Assert.Equal("# Example", File.ReadAllText(Path.Combine(Home, ".claude/skills/review/examples/input.md")));
    Assert.Equal("# Common", File.ReadAllText(Path.Combine(Home, ".agents/skills/common/SKILL.md")));
    Assert.Equal("# Common", File.ReadAllText(Path.Combine(alternateGemini, ".agents/skills/common/SKILL.md")));
    Assert.Equal("# Gemini", File.ReadAllText(Path.Combine(alternateGemini, ".gemini/skills/gemini-only/SKILL.md")));
    Assert.Equal("# Copilot", File.ReadAllText(Path.Combine(Home, ".copilot/skills/copilot-only/SKILL.md")));
    Assert.Equal("# Kiro", File.ReadAllText(Path.Combine(Home, ".kiro/skills/kiro-only/SKILL.md")));
    Assert.Contains("Personal instructions.", File.ReadAllText(instructions));
    Assert.Contains("~/.peoplebudget/harness/profile.json", File.ReadAllText(instructions));
    Assert.True(File.Exists(Path.Combine(Home, ".claude/launch.json")));
  }

  [Fact]
  public async Task BacksUpTheEntireConflictingSkillBeforeReplacingFiles()
  {
    Prepare();
    const string own = ".agents/skills/owned/SKILL.md";
    const string collision = ".agents/skills/collision/SKILL.md";
    var personal = Path.Combine(Home, ".agents/skills/collision/SKILL.md");
    var files = CatalogFiles();
    files[own] = "v1";
    files[collision] = "project skill";
    Write(personal, "personal skill");
    var notes = Path.Combine(Home, ".agents/skills/collision/notes.md");
    Write(notes, "personal notes");
    var installer = new UserHarnessInstaller(Home, VsCode);
    var profile = new InstalledHarnessProfile(Repository, "peoplebudget", Gateway);
    var backup = Assert.Single(await installer.InstallAsync(profile, Published, _catalog, files, CancellationToken.None));
    Assert.Equal("personal skill", ReadBackup(backup, "SKILL.md"));
    Assert.Equal("personal notes", ReadBackup(backup, "notes.md"));
    Assert.Equal("project skill", File.ReadAllText(personal));
    Assert.Equal("personal notes", File.ReadAllText(notes));
    Assert.Equal("project skill", File.ReadAllText(Path.Combine(InstalledHarnessProfile.DirectoryFor(Home),
      "projects/peoplebudget/.agents/skills/collision/SKILL.md")));

    files[own] = "v2";
    await installer.InstallAsync(profile, Published, _catalog, files, CancellationToken.None);
    var installed = Path.Combine(Home, ".agents/skills/owned/SKILL.md");
    Assert.Equal("v2", File.ReadAllText(installed));
    files.Remove(own);
    await installer.InstallAsync(profile, Published, _catalog, files, CancellationToken.None);
    Assert.False(File.Exists(installed));
    Assert.True(File.Exists(personal));
  }

  private static string ReadBackup(string backup, string name)
    => File.ReadAllText(Assert.Single(Directory.EnumerateFiles(backup, name, SearchOption.AllDirectories)));

  [Fact]
  public async Task InstallsGlobalSkillsAndBacksUpOnlyTheGeneratedWorkspaceCopies()
  {
    Prepare();
    const string shared = ".github/skills/shared/SKILL.md";
    const string custom = ".claude/skills/custom/SKILL.md";
    var files = CatalogFiles();
    files[shared] = "# Catalog skill";
    files[custom] = "# Catalog version";
    Write(Path.Combine(Repository, shared), files[shared]);
    Write(Path.Combine(Repository, custom), "# Local edit");
    var installer = new UserHarnessInstaller(Home, VsCode);

    var backup = Assert.Single(await installer.InstallAsync(new(Repository, "peoplebudget", Gateway),
      Published, _catalog, files, CancellationToken.None, Repository));

    Assert.False(Directory.Exists(Path.Combine(Repository, ".github")));
    Assert.Equal("# Catalog skill", ReadBackup(backup, "SKILL.md"));
    Assert.Equal("# Catalog skill", File.ReadAllText(Path.Combine(Home, ".copilot/skills/shared/SKILL.md")));
    Assert.Equal("# Local edit", File.ReadAllText(Path.Combine(Repository, custom)));
  }

  private void Prepare()
  {
    Directory.CreateDirectory(VsCode);
    foreach (var name in new[] { "ma-hooks.dll", "ma-hooks.deps.json", "ma-hooks.runtimeconfig.json" })
      Write(Path.Combine(Published, name), name);
  }

  private static void Write(string path, string content)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, content);
  }

  private static JsonObject Read(string path) => JsonNode.Parse(File.ReadAllText(path))!.AsObject();
  public void Dispose() => _root.Delete(recursive: true);
}
