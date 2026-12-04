using System.Text.Json;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Infrastructure.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Cli;

public class KnowledgeConsultationArgsTests
{
  [Fact]
  public void CodexConsultation_ReceivesDeveloperContext_AndPreservesExistingGuards()
  {
    using var scope = new CliProviderLaunchScope("codex", "knowledge-qa", null,
      new CliAgentResources(PortalKnowledgeConsultation.Instructions, []));
    var args = CliSessionManager.WithConsultationInstructions("codex", ["--sandbox", "read-only"]);
    Assert.Equal(new[] { "--sandbox", "read-only" }, args.Take(2));
    var setting = Assert.Single(args.Where(a => a.StartsWith("developer_instructions=")));
    Assert.Equal(PortalKnowledgeConsultation.Instructions, JsonSerializer.Deserialize<string>(setting.Split('=', 2)[1]));
    Assert.DoesNotContain(args, a => a.Contains("project_doc_max_bytes"));
  }

  [Fact]
  public void Workflow_DoesNotReceiveConsultationOverrides()
  {
    using var scope = new CliProviderLaunchScope("codex", "workflow-step", null,
      new CliAgentResources("workflow instructions", []));
    Assert.Empty(CliSessionManager.WithConsultationInstructions("codex", []));
  }
}
