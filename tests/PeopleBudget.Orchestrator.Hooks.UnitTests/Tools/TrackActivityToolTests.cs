using System.Text.Json.Nodes;
using PeopleBudget.Orchestrator.Hooks.Application.Tools;
using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.UnitTests.Tools;

[Collection(ConsoleCaptureCollection.Name)]
public class TrackActivityToolTests
{
  [Fact]
  public void StartHarnessPrintsTheExecutionForTheConversation()
  {
    var api = Substitute.For<IApiClient>();
    api.Send("POST", "/api/harness/activities", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{\"activityId\":\"activity-1\",\"executionId\":\"execution-1\",\"issueKey\":\"RIC-1\"}"));
    var tool = new TrackActivityTool(api, new InMemoryMirror(), new FakeClock(), new InMemoryActiveExecution());
    var (exit, stdout) = Capture(() => tool.Run(["start-harness", "--issue", "RIC-1"]));
    Assert.Equal(0, exit);
    Assert.Contains("HARNESS_ACTIVITY_ID=activity-1", stdout);
    Assert.Contains("TRACKING_EXECUTION_ID=execution-1", stdout);
  }
  [Fact]
  public void StartActivity_persists_mirror_and_emits_execution_id()
  {
    var api = Substitute.For<IApiClient>();
    api.Send("POST", "/api/executions", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{\"id\":\"exec-9\"}"));
    var mirror = new InMemoryMirror();
    var tool = new TrackActivityTool(api, mirror, new FakeClock(), new InMemoryActiveExecution());

    var (exit, stdout) = Capture(() => tool.Run(["start-activity", "--activity-id", "A1"]));

    Assert.Equal(0, exit);
    Assert.Contains("TRACKING_EXECUTION_ID=exec-9", stdout);
    Assert.Equal("exec-9", mirror.Load("A1")["execution_id"]?.GetValue<string>());
    Assert.Equal("pending", mirror.Load("A1")["status"]?.GetValue<string>());
  }

  [Fact]
  public void StartActivity_api_down_saves_mirror_and_exits_1()
  {
    var api = Substitute.For<IApiClient>();
    api.Send(default!, default!, default, default, default).ReturnsForAnyArgs(new ApiResponse(0, null, "network"));
    var mirror = new InMemoryMirror();
    var tool = new TrackActivityTool(api, mirror, new FakeClock(), new InMemoryActiveExecution());

    var (exit, _) = Capture(() => tool.Run(["start-activity", "--activity-id", "A1"]));

    Assert.Equal(1, exit);
    Assert.True(mirror.Load("A1").ContainsKey("issue"));
    Assert.Null(mirror.Load("A1")["execution_id"]);
  }

  [Theory]
  [InlineData("{\"status\":\"decided\",\"verdict\":\"approved\"}", 0)]
  [InlineData("{\"status\":\"decided\",\"verdict\":\"rejected\"}", 1)]
  [InlineData("{\"status\":\"decided\",\"verdict\":\"adjust\"}", 2)]
  [InlineData("{\"status\":\"cancelled\"}", 4)]
  [InlineData("{\"status\":\"timedout\"}", 3)]
  public void RequestApproval_maps_gate_verdict_to_exit_code(string gateBody, int expected)
  {
    var mirror = new InMemoryMirror();
    var seeded = new JsonObject { ["issue"] = "RIC", ["execution_id"] = "exec" };
    mirror.Save("RIC", seeded);

    var api = Substitute.For<IApiClient>();
    api.Send("POST", "/api/executions/exec/gates", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, "{\"id\":\"gate1\"}"));
    api.Send("GET", "/api/executions/exec/gates/gate1", Arg.Any<JsonNode?>(), Arg.Any<bool>(), Arg.Any<int>())
      .Returns(new ApiResponse(200, gateBody));

    var tool = new TrackActivityTool(api, mirror, new FakeClock(), new InMemoryActiveExecution());

    var (exit, stdout) = Capture(() =>
      tool.Run(["request-approval", "--issue", "RIC", "--gate", "po-final", "--timeout", "10"]));

    Assert.Equal(expected, exit);
    Assert.Contains("GATE_ID=gate1", stdout);
  }

  /// <summary>Step nao se registra a mao: o MAF grava cada um na execucao. Os subcomandos que
  /// faziam isso sairam e nao podem voltar sem ninguem perceber.</summary>
  [Theory]
  [InlineData("start-step")]
  [InlineData("end-step")]
  [InlineData("retry")]
  public void RegistroManualDeStep_NaoExisteMais(string subcommand)
  {
    var api = Substitute.For<IApiClient>();
    var tool = new TrackActivityTool(api, new InMemoryMirror(), new FakeClock(), new InMemoryActiveExecution());

    var (exit, stdout) = Capture(() =>
      tool.Run([subcommand, "--issue", "RIC-1", "--agent-id", "po", "--step-order", "1.0"]));

    Assert.Equal(2, exit);
    Assert.Contains("MAF", stdout);
    api.DidNotReceiveWithAnyArgs().Send(default!, default!, default, default, default);
  }

  private static (int Exit, string StdOut) Capture(Func<int> action)
  {
    var original = Console.Out;
    var buffer = new StringWriter();
    Console.SetOut(buffer);
    try
    {
      var exit = action();
      return (exit, buffer.ToString());
    }
    finally
    {
      Console.SetOut(original);
    }
  }

  private sealed class FakeClock : IClock
  {
    private DateTimeOffset _now = new(2026, 7, 11, 9, 0, 0, TimeSpan.Zero);
    public DateTimeOffset UtcNow => _now;
    public void Sleep(TimeSpan duration) => _now = _now.Add(duration);
  }

  [Fact]
  public void StartActivity_na_mesma_issue_nao_herda_o_encerramento_anterior()
  {
    var api = Substitute.For<IApiClient>();
    api.Send(default!, default!, default, default, default)
      .ReturnsForAnyArgs(new ApiResponse(200, "{\"id\":\"exec-2\"}"));

    var mirror = new InMemoryMirror();
    var tool = new TrackActivityTool(api, mirror, new FakeClock(), new InMemoryActiveExecution());

    Capture(() => tool.Run(["start-activity", "--activity-id", "A1", "--issue", "ISS-1"]));
    Capture(() => tool.Run(
      ["end-activity", "--issue", "ISS-1", "--status", "completed", "--final-verdict", "entregue"]));

    Capture(() => tool.Run(["start-activity", "--activity-id", "A2", "--issue", "ISS-1"]));

    var state = mirror.Load("ISS-1");

    Assert.Equal("pending", state["status"]?.GetValue<string>());
    Assert.False(state.ContainsKey("ended_at"));
    Assert.False(state.ContainsKey("final_verdict"));
    Assert.False(state.ContainsKey("duration_seconds"));
  }
}
