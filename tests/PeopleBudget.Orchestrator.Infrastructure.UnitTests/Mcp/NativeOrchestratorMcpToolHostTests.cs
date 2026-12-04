using System.Text.Json;
using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.Mcp;
using PeopleBudget.Orchestrator.Application.Models.Mcp;
using PeopleBudget.Orchestrator.Application.Commands.Executions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Executions;
using PeopleBudget.Orchestrator.Infrastructure.Mcp.Native;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Mcp;

public class NativeOrchestratorMcpToolHostTests
{
  [Fact]
  public async Task ParallelCallsCannotExchangeTheirDatabaseEnvironment()
  {
    var context = new NativeMcpInvocationContext();
    var tools = new ParallelContextToolSet(context);
    var host = new NativeOrchestratorMcpToolHost([tools], context);
    var dev = new NativeMcpServerContext("mongodb-dev", Guid.NewGuid(), new Dictionary<string, string>());
    var prod = new NativeMcpServerContext("mongodb-prod", Guid.NewGuid(), new Dictionary<string, string>());
    var results = await Task.WhenAll(host.InvokeAsync("environment", [], server: dev), host.InvokeAsync("environment", [], server: prod));
    Assert.Equal("mongodb-dev", results[0].Output);
    Assert.Equal("mongodb-prod", results[1].Output);
    Assert.Null(context.Server);
  }

  private sealed class ParallelContextToolSet(NativeMcpInvocationContext context) : INativeMcpToolSet
  {
    private readonly TaskCompletionSource<bool> _bothStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _started;
    public IReadOnlyList<NativeMcpTool> Tools => [new("environment", "test", "{}")];
    public bool Handles(string name) => name == "environment";
    public async Task<string> InvokeAsync(string name, IReadOnlyDictionary<string, object> arguments, CancellationToken ct = default)
    {
      if (Interlocked.Increment(ref _started) == 2) _bothStarted.SetResult(true);
      await _bothStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
      return context.Server?.Name ?? "missing";
    }
  }

  private readonly IOrchestratorDatabaseReadService _databaseRead = Substitute.For<IOrchestratorDatabaseReadService>();
  private readonly IMediator _mediator = Substitute.For<IMediator>();

  private NativeOrchestratorMcpToolHost CreateHost()
    => new(
    [
      new DatabaseReadMcpToolSet(_databaseRead),
      new WorkflowTrackingMcpToolSet(_mediator)
    ]);

  [Theory]
  [InlineData("{ORCHESTRATOR_NATIVE}", true)]
  [InlineData("\"{ORCHESTRATOR_NATIVE}\" --stdio", false)]
  [InlineData("{PB_MCP}", false)]
  [InlineData("npx -y mongodb-mcp-server", false)]
  [InlineData("", false)]
  [InlineData(null, false)]
  public void Owns_LooksAtCommandMarker_NotServerName(string? command, bool expected)
  {
    Assert.Equal(expected, CreateHost().Owns(command));
  }

  [Fact]
  public void Tools_ComposesEveryRegisteredToolSet()
  {
    var names = CreateHost().Tools.Select(tool => tool.Name).ToList();

    Assert.Contains("orchestrator_db_read_list_collections", names);
    Assert.Contains("orchestrator_db_read_find", names);
    Assert.Contains("orchestrator_db_read_count", names);
    Assert.Contains("workflow_api_start_tracking", names);
    Assert.Contains("workflow_api_approve_step", names);
    Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
  }

  /// <summary>O host anuncia por perfil: a tool que exige um tracker so sai para o projeto que
  /// o tem, e as sem requisito saem para todos.</summary>
  [Fact]
  public void ToolsFor_WithholdsToolsTheProfileDoesNotMeet()
  {
    var host = new NativeOrchestratorMcpToolHost([new RequirementToolSet()]);

    var jiraProject = Domain.ValueObjects.UserCapabilityProfile.FromCapabilities(["tracker:jira"]);
    var linearProject = Domain.ValueObjects.UserCapabilityProfile.FromCapabilities(["tracker:linear"]);

    Assert.Equal(["universal", "so_jira"], host.ToolsFor(jiraProject).Select(tool => tool.Name).ToArray());
    Assert.Equal(["universal"], host.ToolsFor(linearProject).Select(tool => tool.Name).ToArray());
    Assert.Equal(2, host.Tools.Count);
  }

  private sealed class RequirementToolSet : INativeMcpToolSet
  {
    public IReadOnlyList<NativeMcpTool> Tools { get; } =
    [
      new NativeMcpTool("universal", "Serve a todo projeto", "{}"),
      new NativeMcpTool("so_jira", "Serve a projeto Jira", "{}", ["tracker:jira"])
    ];

    public bool Handles(string toolName) => Tools.Any(tool => tool.Name == toolName);

    public Task<string> InvokeAsync(
      string toolName,
      IReadOnlyDictionary<string, object> arguments,
      CancellationToken ct = default)
      => Task.FromResult(string.Empty);
  }

  [Fact]
  public void Tools_DeclareParseableJsonSchema()
  {
    foreach (var tool in CreateHost().Tools)
    {
      var document = JsonDocument.Parse(tool.InputSchemaJson);
      Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
      Assert.Equal("object", document.RootElement.GetProperty("type").GetString());
    }
  }

  [Fact]
  public async Task InvokeAsync_UnknownTool_ReturnsFailureInsteadOfThrowing()
  {
    var result = await CreateHost().InvokeAsync("nao_existe", []);

    Assert.False(result.Success);
    Assert.Contains("nao e servida em processo", result.Error);
    Assert.Equal(NativeOrchestratorMcpToolHost.InProcessInvocationSource, result.InvocationSource);
  }

  [Fact]
  public async Task InvokeAsync_MissingRequiredArgument_ReturnsFailureInsteadOfThrowing()
  {
    var result = await CreateHost().InvokeAsync("orchestrator_db_read_find", []);

    Assert.False(result.Success);
    Assert.Contains("collection", result.Error);
  }

  [Fact]
  public async Task InvokeAsync_ListCollections_DelegatesToReadService()
  {
    _databaseRead.ListCollectionsAsync(Arg.Any<CancellationToken>())
      .Returns(new List<string> { "agents", "mcp_servers" });

    var result = await CreateHost().InvokeAsync("orchestrator_db_read_list_collections", []);

    Assert.True(result.Success);
    Assert.Contains("mcp_servers", result.Output);
    Assert.Equal("read", result.AccessMode);
  }

  [Fact]
  public async Task InvokeAsync_Find_PassesArgumentsThroughAndProjectsCount()
  {
    _databaseRead
      .FindAsync("mcp_servers", "{\"name\":\"jira\"}", null, 5, Arg.Any<CancellationToken>())
      .Returns(new OrchestratorDatabaseFindResult("mcp_servers", new List<string> { "{ }", "{ }" }));

    var result = await CreateHost().InvokeAsync("orchestrator_db_read_find", new Dictionary<string, object>
    {
      ["collection"] = "mcp_servers",
      ["filterJson"] = "{\"name\":\"jira\"}",
      ["limit"] = "5"
    });

    Assert.True(result.Success);
    Assert.Contains("\"count\":2", result.Output);
  }

  [Fact]
  public async Task InvokeAsync_Count_DelegatesToReadService()
  {
    _databaseRead.CountAsync("agents", null, Arg.Any<CancellationToken>()).Returns(14L);

    var result = await CreateHost().InvokeAsync("orchestrator_db_read_count", new Dictionary<string, object>
    {
      ["collection"] = "agents"
    });

    Assert.True(result.Success);
    Assert.Contains("\"count\":14", result.Output);
  }

  [Fact]
  public async Task InvokeAsync_ApproveStep_SendsCommandWithDecimalStepOrder()
  {
    ApproveExecutionStepCommand? captured = null;
    _mediator
      .Send(Arg.Do<ApproveExecutionStepCommand>(command => captured = command), Arg.Any<CancellationToken>())
      .Returns(call => Task.FromResult<ExecutionDto>(null!));

    var result = await CreateHost().InvokeAsync("workflow_api_approve_step", new Dictionary<string, object>
    {
      ["executionId"] = "exec-1",
      ["stepOrder"] = "3",
      ["approved"] = "true"
    });

    Assert.True(result.Success);
    Assert.NotNull(captured);
    Assert.Equal("exec-1", captured!.ExecutionId);
    Assert.Equal(3, captured.StepOrder);
    Assert.True(captured.Approved);
    Assert.Equal("write", result.AccessMode);
  }

  [Fact]
  public async Task InvokeAsync_GetExecution_SendsQuery()
  {
    GetExecutionQuery? captured = null;
    _mediator
      .Send(Arg.Do<GetExecutionQuery>(query => captured = query), Arg.Any<CancellationToken>())
      .Returns(call => Task.FromResult<ExecutionDto>(null!));

    var result = await CreateHost().InvokeAsync("workflow_api_get_execution", new Dictionary<string, object>
    {
      ["executionId"] = "exec-9"
    });

    Assert.True(result.Success);
    Assert.Equal("exec-9", captured!.Id);
  }

  [Fact]
  public async Task InvokeAsync_StartTracking_WithoutExecutionContext_DoesNotFail()
  {
    var result = await CreateHost().InvokeAsync("workflow_api_start_tracking", new Dictionary<string, object>
    {
      ["sprint"] = "S1",
      ["activity"] = "RIC-228"
    });

    Assert.True(result.Success);
    Assert.Contains("RIC-228", result.Output);
  }

  [Fact]
  public void ToolSets_ClaimOnlyTheirOwnTools()
  {
    var database = new DatabaseReadMcpToolSet(_databaseRead);
    var workflow = new WorkflowTrackingMcpToolSet(_mediator);

    Assert.True(database.Handles("orchestrator_db_read_find"));
    Assert.False(database.Handles("workflow_api_start_tracking"));
    Assert.True(workflow.Handles("workflow_api_start_tracking"));
    Assert.False(workflow.Handles("orchestrator_db_read_find"));
  }
}
