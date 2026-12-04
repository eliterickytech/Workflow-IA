using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class KiroResourceBundleTests : IDisposable
{
  private readonly string _workspace = Path.Combine(Path.GetTempPath(), "kiro resources " + Guid.NewGuid().ToString("N"));
  private readonly string _identity = Guid.NewGuid().ToString("N");
  private readonly List<string> _homes = [];
  private CliPreparedContext? _prepared;

  public KiroResourceBundleTests() => Directory.CreateDirectory(Path.Combine(_workspace, ".git"));

  private static CliSkillResource Skill(string name, string content) => new(name, "Descricao atual do Portal", content,
    [new("references/template.md", "TEMPLATE ATUAL")]);

  private string Prepare(CliAgentResources context, string? identity = null)
  {
    using var scope = new CliProviderLaunchScope("kiro", identity ?? _identity, "TEMPORARY_KEY_NEVER_PERSIST", context);
    _homes.Add(KiroLaunchProfile.HomeDirectory());
    KiroLaunchProfile.Prepare(null, workingDirectory: _workspace);
    _prepared = scope.PreparedContext;
    return File.ReadAllText(Path.Combine(KiroLaunchProfile.HomeDirectory(), "agents", KiroLaunchProfile.AgentName + ".md"));
  }

  private static JsonElement Field(string profile, string field) => JsonSerializer.Deserialize<JsonElement>(
    profile.Split('\n').Single(line => line.StartsWith(field + ": ", StringComparison.Ordinal))[(field.Length + 2)..]);

  private string ResourcePath(string uri) => Path.GetFullPath(Path.Combine(_workspace, uri[(uri.IndexOf("://", StringComparison.Ordinal) + 3)..]));

  [Fact]
  public void Resources_LoadOnlyExplicitPortalContextAndCurrentAttachments()
  {
    File.WriteAllText(Path.Combine(_workspace, "AGENTS.md"), "UNRELATED_ROOT_BOOTSTRAP");
    var stale = Path.Combine(_workspace, ".kiro", "skills", "stale-workflow");
    Directory.CreateDirectory(stale);
    File.WriteAllText(Path.Combine(stale, "SKILL.md"), "STALE_PROCEDURE");
    var profile = Prepare(new("CURRENT_PORTAL_INSTRUCTIONS", [Skill("portal-read", "CURRENT_PROCEDURE")], ["read_allowed"]));
    var resources = Field(profile, "resources").EnumerateArray().Select(item => item.GetString()!).ToArray();
    Assert.Equal(3, resources.Length);
    Assert.EndsWith("AGENTS.md", resources[0]);
    Assert.EndsWith("portal-step.md", resources[1]);
    Assert.Equal("CURRENT_PORTAL_INSTRUCTIONS", File.ReadAllText(ResourcePath(resources[1])));
    var procedure = ResourcePath(resources[2]);
    Assert.StartsWith("skill://", resources[2]);
    Assert.Contains("CURRENT_PROCEDURE", File.ReadAllText(procedure));
    Assert.Equal("TEMPLATE ATUAL", File.ReadAllText(Path.Combine(Path.GetDirectoryName(procedure)!, "references", "template.md")));
    Assert.DoesNotContain("STALE_PROCEDURE", string.Join("\n", resources.Select(uri => File.ReadAllText(ResourcePath(uri)))));
    Assert.DoesNotContain("UNRELATED_ROOT_BOOTSTRAP", string.Join("\n", resources.Select(uri => File.ReadAllText(ResourcePath(uri)))));
    Assert.All(_homes.Distinct().SelectMany(home => Directory.GetFiles(home, "*", SearchOption.AllDirectories)),
      file => Assert.DoesNotContain("TEMPORARY_KEY_NEVER_PERSIST", File.ReadAllText(file)));
  }

  [Fact]
  public void RevokedSkill_IsAbsentFromNextProfileEvenInSameConversation()
  {
    Prepare(new("FIRST", [Skill("first-skill", "FIRST_ONLY")], []));
    var second = Prepare(new("SECOND", [Skill("second-skill", "SECOND_ONLY")], []));
    var paths = Field(second, "resources").EnumerateArray().Select(item => ResourcePath(item.GetString()!)).ToArray();
    Assert.DoesNotContain(paths, path => path.Contains("first-skill"));
    Assert.Contains(paths, path => path.Contains("second-skill"));
    Assert.DoesNotContain("FIRST_ONLY", string.Join("\n", paths.Select(File.ReadAllText)));
  }

  [Fact]
  public void ContextFingerprint_IsStable_ChangesForAttachmentUpdates_AndSupportsReversion()
  {
    var original = new CliAgentResources("ROLE", [Skill("portal-read", "PROCEDURE")], ["read_allowed"]);
    var first = Prepare(original);
    var previous = Assert.IsType<CliPreparedContext>(_prepared);
    var repeated = Prepare(original);
    Assert.Equal(previous.Fingerprint, _prepared!.Fingerprint);
    Assert.Equal(Field(first, "resources").GetRawText(), Field(repeated, "resources").GetRawText());
    var changed = original with { Skills = [original.Skills.Single() with { Attachments = [new("references/template.md", "TEMPLATE NOVO")] }] };
    var next = Prepare(changed);
    Assert.NotEqual(previous.Fingerprint, _prepared!.Fingerprint);
    var procedure = ResourcePath(Field(next, "resources")[2].GetString()!);
    Assert.Contains(Path.GetRelativePath(_workspace, procedure).Replace('\\', '/'), _prepared.ResourceManifest);
    Assert.Equal("TEMPLATE NOVO", File.ReadAllText(Path.Combine(Path.GetDirectoryName(procedure)!, "references", "template.md")));
    Prepare(original);
    Assert.Equal(previous.Fingerprint, _prepared!.Fingerprint);
  }

  [Fact]
  public void Permissions_ExposeExactMcpToolsAndSkill_WithoutNativeDelegation()
  {
    var profile = Prepare(new("ROLE", [Skill("portal-read", "PROCEDURE")], ["read_allowed"]));
    var tools = Field(profile, "tools").EnumerateArray().Select(tool => tool.GetString()).ToArray();
    Assert.Contains("disclose_context", tools);
    Assert.Contains("@peoplebudget/read_allowed", tools);
    Assert.DoesNotContain("@peoplebudget", tools);
    var rules = Field(profile, "permissions").GetProperty("rules").EnumerateArray().ToArray();
    Assert.Contains(rules, rule => rule.GetProperty("capability").GetString() == "subagent" && rule.GetProperty("effect").GetString() == "deny");
    Assert.Contains(rules, rule => rule.GetProperty("capability").GetString() == "power" && rule.GetProperty("effect").GetString() == "deny");
    var mcpDeny = rules.Single(rule => rule.GetProperty("capability").GetString() == "mcp" && rule.GetProperty("effect").GetString() == "deny");
    Assert.Equal("peoplebudget/read_allowed", mcpDeny.GetProperty("exclude")[0].GetString());
    var skillDeny = rules.Single(rule => rule.GetProperty("capability").GetString() == "skill" && rule.GetProperty("effect").GetString() == "deny");
    Assert.Equal("portal-read", skillDeny.GetProperty("exclude")[0].GetString());
  }

  [Fact]
  public void AttachmentTraversal_IsRejectedInsteadOfEscapingBundle()
  {
    var skill = new CliSkillResource("portal-read", "d", "content", [new("../../outside.md", "escape")]);
    Assert.Throws<DomainException>(() => Prepare(new("ROLE", [skill], [])));
    Assert.False(File.Exists(Path.Combine(_workspace, "outside.md")));
  }

  public void Dispose()
  {
    Directory.Delete(_workspace, true);
    foreach (var home in _homes.Distinct()) if (Directory.Exists(home)) Directory.Delete(home, true);
  }
}
