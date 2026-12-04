using System.Text.Json;
using MediatR;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Workflow;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.ValueObjects;
using AgentAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Agent.Agent;
using WorkflowAggregate = PeopleBudget.Orchestrator.Domain.Aggregates.Workflow.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native.Workflow;

// Cobre as ferramentas nativas de tracking de workflow: montagem do payload
// tracking-only (StartTracking/RecordStep/Complete/Fail/List), delegacao ao
// MediatR (ApproveStep/GetExecution), parsers (data/guid/status/projetos) e o
// Serialize customizado para ExecutionDto.
public class WorkflowTrackingNativeToolsTests
{
  private static readonly Guid ExecId = Guid.Parse("11111111-1111-1111-1111-111111111111");
  private static readonly Guid UserGuid = Guid.Parse("22222222-2222-2222-2222-222222222222");

  private readonly IMediator _mediator = Substitute.For<IMediator>();
  private readonly ProvidedAgentTools _sink = new();

  private static AgentExecutionRequest BuildRequest()
  {
    var agent = AgentAggregate.Create("Dev", "d", Guid.NewGuid());
    var workflow = WorkflowAggregate.Create("wf", "d", EWorkflowType.Middle, EWorkflowContext.Backend, Guid.NewGuid());
    workflow.AddStep(AgentId.CreateNew(), "A", 1);
    return new AgentExecutionRequest(
      agent, "the-activity", "REQ-CONTEXT", new List<string> { "P1", "P2" }, workflow, workflow.Steps.First(),
      ComposedPromptContext.FromFlat("", "", 0), new ResolvedLlmConfig("k", "gpt-4o", null, "tier"),
      null, new UserId(UserGuid), ExecId);
  }

  private WorkflowTrackingNativeTools CreateSut() => new(_mediator, BuildRequest(), _sink);

  private static ExecutionDto SampleDto(string id = "e1") => new(
    id, "wf", "sprint", "activity", "Running", "ctx", new List<string>(), null,
    new List<ExecutionStepDto>(), new List<ExecutionActionDto>(), new List<ExecutionArtifactDto>(),
    0, 0m, DateTime.UtcNow, null, "00:00:00");

  // Exposicao do Serialize protegido para exercitar os tres ramos do switch.
  private sealed class SerializeProbe : WorkflowTrackingNativeTools
  {
    public SerializeProbe(IMediator mediator, AgentExecutionRequest request, ProvidedAgentTools sink)
      : base(mediator, request, sink) { }
    public string CallSerialize(object result) => Serialize(result);
  }

  // ── StartTrackingAsync ────────────────────────────────────────────────────

  [Fact]
  public async Task StartTrackingAsync_Defaults_UsesRequestFallbacks()
  {
    var sut = CreateSut();

    var output = await sut.StartTrackingAsync("sprint", "activity");

    Assert.Contains("REQ-CONTEXT", output);
    Assert.Contains(ExecId.ToString(), output);
    Assert.Contains(UserGuid.ToString(), output);
    Assert.Contains("TrackedInCurrentExecution", output);
    Assert.Contains("P1", output);
    Assert.Equal("write", Assert.Single(_sink.Invocations).AccessMode);
  }

  [Fact]
  public async Task StartTrackingAsync_ExplicitValues_OverridesAndParsesDistinctProjects()
  {
    var sut = CreateSut();

    var output = await sut.StartTrackingAsync(
      "sprint", "activity", context: "MYCTX", projects: "svc1, svc2 ; svc1", userId: "custom-user");

    using var doc = JsonDocument.Parse(output);
    var root = doc.RootElement;
    Assert.Equal("MYCTX", root.GetProperty("context").GetString());
    Assert.Equal("custom-user", root.GetProperty("userId").GetString());
    var projects = root.GetProperty("projects").EnumerateArray().Select(e => e.GetString()).ToList();
    Assert.Equal(2, projects.Count);
    Assert.Contains("svc1", projects);
    Assert.Contains("svc2", projects);
  }

  // ── RecordStepAsync / CompleteExecutionAsync / FailExecutionAsync ─────────

  [Fact]
  public async Task RecordStepAsync_ReturnsTracePayload()
  {
    var sut = CreateSut();

    var output = await sut.RecordStepAsync("e1", "AgentA", 2, "out", 100, 0.5m, "agent-guid");

    Assert.Contains("RecordedInAgentTrace", output);
    Assert.Contains("AgentA", output);
    Assert.Equal("write", Assert.Single(_sink.Invocations).AccessMode);
  }

  [Fact]
  public async Task CompleteExecutionAsync_ReturnsCompletedPayload()
  {
    var sut = CreateSut();

    var output = await sut.CompleteExecutionAsync("e1");

    Assert.Contains("CompletedInAgentTrace", output);
    Assert.Equal("write", Assert.Single(_sink.Invocations).AccessMode);
  }

  [Fact]
  public async Task FailExecutionAsync_ReturnsFailedPayloadWithReason()
  {
    var sut = CreateSut();

    var output = await sut.FailExecutionAsync("e1", "boom reason");

    Assert.Contains("FailedInAgentTrace", output);
    Assert.Contains("boom reason", output);
    Assert.Equal("write", Assert.Single(_sink.Invocations).AccessMode);
  }

  // ── ApproveStepAsync / GetExecutionAsync (MediatR) ────────────────────────

  [Fact]
  public async Task ApproveStepAsync_SendsCommandAndSerializesDto()
  {
    _mediator.Send(Arg.Any<ApproveExecutionStepCommand>(), Arg.Any<CancellationToken>()).Returns(SampleDto("approved-exec"));
    var sut = CreateSut();

    var output = await sut.ApproveStepAsync("e1", 2, approved: true, feedback: "fb");

    Assert.Contains("approved-exec", output);
    Assert.Equal("write", Assert.Single(_sink.Invocations).AccessMode);
    await _mediator.Received(1).Send(
      Arg.Is<ApproveExecutionStepCommand>(c => c.ExecutionId == "e1" && c.StepOrder == 2 && c.Approved && c.Feedback == "fb"),
      Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task GetExecutionAsync_SendsQueryWithReadAccess()
  {
    _mediator.Send(Arg.Any<GetExecutionQuery>(), Arg.Any<CancellationToken>()).Returns(SampleDto("fetched"));
    var sut = CreateSut();

    var output = await sut.GetExecutionAsync("e1");

    Assert.Contains("fetched", output);
    Assert.Equal("read", Assert.Single(_sink.Invocations).AccessMode);
    await _mediator.Received(1).Send(Arg.Is<GetExecutionQuery>(q => q.Id == "e1"), Arg.Any<CancellationToken>());
  }

  // ── ListExecutionsAsync (parsers) ─────────────────────────────────────────

  [Fact]
  public async Task ListExecutionsAsync_ValidInputs_ParsesDateGuidStatus()
  {
    var sut = CreateSut();
    var wf = Guid.NewGuid();

    var output = await sut.ListExecutionsAsync(
      sprint: "s1", activity: "a1", project: "p1", agentName: "ag1",
      status: "Running", workflowId: wf.ToString(), fromIso: "2026-01-01", toIso: "2026-02-01");

    using var doc = JsonDocument.Parse(output);
    var root = doc.RootElement;
    Assert.Equal(wf.ToString(), root.GetProperty("workflowId").GetString());
    // Enum serializado como numero (sem JsonStringEnumConverter nas Web options).
    Assert.Equal((int)EExecutionStatus.Running, root.GetProperty("status").GetInt32());
    Assert.Equal(JsonValueKind.String, root.GetProperty("from").ValueKind);
    Assert.Equal("read", Assert.Single(_sink.Invocations).AccessMode);
  }

  [Fact]
  public async Task ListExecutionsAsync_InvalidInputs_NullsParsedFields()
  {
    var sut = CreateSut();

    var output = await sut.ListExecutionsAsync(
      status: "not-a-status", workflowId: "not-a-guid", fromIso: "not-a-date");

    using var doc = JsonDocument.Parse(output);
    var root = doc.RootElement;
    Assert.Equal(JsonValueKind.Null, root.GetProperty("workflowId").ValueKind);
    Assert.Equal(JsonValueKind.Null, root.GetProperty("status").ValueKind);
    Assert.Equal(JsonValueKind.Null, root.GetProperty("from").ValueKind);
  }

  // ── Serialize override ────────────────────────────────────────────────────

  [Fact]
  public void Serialize_ExecutionDto_ProducesJsonObject()
  {
    var probe = new SerializeProbe(_mediator, BuildRequest(), _sink);

    var json = probe.CallSerialize(SampleDto("dto-1"));

    Assert.Contains("dto-1", json);
    Assert.StartsWith("{", json);
  }

  [Fact]
  public void Serialize_ExecutionDtoList_ProducesJsonArray()
  {
    var probe = new SerializeProbe(_mediator, BuildRequest(), _sink);
    IReadOnlyList<ExecutionDto> list = new List<ExecutionDto> { SampleDto("a"), SampleDto("b") };

    var json = probe.CallSerialize(list);

    Assert.StartsWith("[", json);
    Assert.Contains("\"a\"", json);
    Assert.Contains("\"b\"", json);
  }

  [Fact]
  public void Serialize_PlainObject_UsesDefaultSerialization()
  {
    var probe = new SerializeProbe(_mediator, BuildRequest(), _sink);

    var json = probe.CallSerialize(new { name = "value" });

    Assert.Contains("\"name\":\"value\"", json);
  }
}
