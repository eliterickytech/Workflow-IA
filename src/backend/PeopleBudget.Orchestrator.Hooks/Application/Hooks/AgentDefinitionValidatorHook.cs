using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;
using PeopleBudget.Orchestrator.Hooks.Domain;

namespace PeopleBudget.Orchestrator.Hooks.Application.Hooks;

public sealed class AgentDefinitionValidatorHook(IWorkspace workspace, IMessageTemplates templates) : IHook
{

  public string Name => "agent_definition_validator";

  public HookDecision Execute(HookPayload payload)
  {
    var fp = payload.FilePath;
    if (string.IsNullOrWhiteSpace(fp)) return HookDecision.Allow();

    var norm = fp.Replace('\\', '/');
    var name = Path.GetFileName(norm).ToLowerInvariant();

    if (name.EndsWith(".agent.md", StringComparison.Ordinal))
    {
      var missing = CheckAgentTrio(norm);
      if (missing.Count > 0)
      {
        return HookDecision.Warn(TemplateText.Substitute(
          templates.Load(Name, "warn-agent-trio"),
          ("AGENT_FILE", Path.GetFileName(norm)),
          ("MISSING", "  - " + string.Join("\n  - ", missing))));
      }
    }

    return HookDecision.Allow();
  }

  private List<string> CheckAgentTrio(string agentFile)
  {
    var fileName = Path.GetFileName(agentFile);
    var name = fileName.EndsWith(".agent.md", StringComparison.Ordinal)
      ? fileName[..^".agent.md".Length]
      : Path.GetFileNameWithoutExtension(fileName);

    var missing = new List<string>();
    if (!workspace.FileExists(Path.Combine(workspace.ProjectRoot, ".ai", "_shared", "instructions", $"{name}.instructions.md")))
      missing.Add($".ai/_shared/instructions/{name}.instructions.md");
    if (!workspace.FileExists(Path.Combine(workspace.ProjectRoot, ".ai", "_shared", "guardrails", $"{name}.guardrails.md")))
      missing.Add($".ai/_shared/guardrails/{name}.guardrails.md");
    return missing;
  }
}
