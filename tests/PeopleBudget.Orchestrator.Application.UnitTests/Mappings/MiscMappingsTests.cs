using PeopleBudget.Orchestrator.Application.Mappings;
using PeopleBudget.Orchestrator.Domain.Aggregates.McpServer;
using PeopleBudget.Orchestrator.Domain.Aggregates.PromptTemplate;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.UnitTests.Mappings;

// Cobre ExecutionGateMappings, PromptTemplateMappings e McpServerMappings.
public class MiscMappingsTests
{
  // ── ExecutionGateMappings ─────────────────────────────────────────────────

  [Fact]
  public void ExecutionGate_ToDto_Pending_MapsNullDecisionFields()
  {
    var executionId = Guid.NewGuid();
    var activityId = Guid.NewGuid();
    var gate = ExecutionGate.Request(executionId, activityId, "mesa-redonda", "{\"votes\":1}", "hook-user", 3);

    var dto = gate.ToDto();

    Assert.Equal(gate.Id.ToString(), dto.Id);
    Assert.Equal(executionId.ToString(), dto.ExecutionId);
    Assert.Equal(activityId.ToString(), dto.ActivityId);
    Assert.Equal("mesa-redonda", dto.GateName);
    Assert.Equal("Pending", dto.Status);
    Assert.Equal("{\"votes\":1}", dto.Details);
    Assert.Null(dto.Verdict);
    Assert.Null(dto.Comment);
    Assert.Equal("hook-user", dto.RequestedBy);
    Assert.Null(dto.DecidedAt);
    Assert.Null(dto.DecidedBy);
    Assert.Equal(3, dto.StepOrder);
  }

  [Fact]
  public void ExecutionGate_ToDto_Decided_MapsVerdictAndDecider()
  {
    var gate = ExecutionGate.Request(Guid.NewGuid(), Guid.NewGuid(), "po-final", null, "hook-user", 4);
    var decidedBy = Guid.NewGuid();
    gate.Decide("ENTREGUE", "tudo certo", decidedBy);

    var dto = gate.ToDto();

    Assert.Equal("Decided", dto.Status);
    Assert.Equal("ENTREGUE", dto.Verdict);
    Assert.Equal("tudo certo", dto.Comment);
    Assert.NotNull(dto.DecidedAt);
    Assert.Equal(decidedBy.ToString(), dto.DecidedBy);
  }

  [Fact]
  public void ExecutionGate_ToDto_NullActivityAndStepOrder_MapsNulls()
  {
    var gate = ExecutionGate.Request(Guid.NewGuid(), null, "gate", null, null);

    var dto = gate.ToDto();

    Assert.Null(dto.ActivityId);
    Assert.Null(dto.StepOrder);
    Assert.Null(dto.Details);
    Assert.Null(dto.RequestedBy);
  }

  // ── PromptTemplateMappings ────────────────────────────────────────────────

  [Fact]
  public void PromptTemplate_ToDto_MapsAllFields()
  {
    var createdBy = Guid.NewGuid();
    var template = PromptTemplate.Create(
      "Sistema", "Voce e um agente.", createdBy,
      displayName: "Sistema Base",
      groupBy: "Agents",
      description: "Prompt base do sistema",
      tooltip: "dica",
      version: "v2");

    var dto = template.ToDto();

    Assert.Equal(template.Id.Value.ToString(), dto.Id);
    Assert.Equal("Sistema", dto.Name);
    Assert.Equal("Sistema Base", dto.DisplayName);
    Assert.Equal("Voce e um agente.", dto.Content);
    Assert.Equal("v2", dto.Version);
    Assert.Equal("Agents", dto.GroupBy);
    Assert.Equal("Prompt base do sistema", dto.Description);
    Assert.Equal("dica", dto.Tooltip);
    Assert.Equal(createdBy.ToString(), dto.CreatedBy);
    Assert.Null(dto.UpdatedBy);
    Assert.True(dto.IsActive);
    Assert.Equal(template.CreatedAt, dto.CreatedAt);
    Assert.Equal(template.UpdatedAt, dto.UpdatedAt);
  }

  // ── McpServerMappings ─────────────────────────────────────────────────────

  [Fact]
  public void McpServer_ToDto_WithTools_MapsIdentityAndTools()
  {
    var server = McpServer.Create(
      "filesystem", "stdio", "npx", null,
      new List<string> { "-y", "@modelcontextprotocol/server-filesystem" },
      new Dictionary<string, string> { { "ROOT", "/data" } });
    server.AddTool("read_file", "Le arquivo");

    var dto = server.ToDto();

    Assert.Equal(server.Id.Value.ToString(), dto.Id);
    Assert.Equal("filesystem", dto.Name);
    Assert.Equal("stdio", dto.Transport);
    Assert.Equal("npx", dto.Command);
    // ApiKey nunca sai em claro — apenas o flag.
    Assert.Equal(2, dto.Args.Count);
    Assert.True(dto.Environment.ContainsKey("ROOT"));
    Assert.True(dto.IsActive);
    Assert.Single(dto.Tools);
    Assert.Equal("read_file", dto.Tools[0].Name);
    Assert.Equal("Le arquivo", dto.Tools[0].Description);
  }

  [Fact]
  public void McpServer_ToDto_WithoutTools_MapsEmptyCollections()
  {
    var server = McpServer.Create("remote", "http", null, "https://mcp.example", null, null);

    var dto = server.ToDto();

    Assert.Equal("https://mcp.example", dto.ServerUrl);
    Assert.Null(dto.Command);
    Assert.Empty(dto.Args);
    Assert.Empty(dto.Environment);
    Assert.Empty(dto.Tools);
  }
}
