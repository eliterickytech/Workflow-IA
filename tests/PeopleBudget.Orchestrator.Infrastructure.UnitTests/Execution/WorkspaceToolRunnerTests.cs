using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Infrastructure.Execution;

namespace PeopleBudget.Orchestrator.Infrastructure.UnitTests.Execution;

public sealed class WorkspaceToolRunnerTests : IDisposable
{
  private readonly string _root = Path.Combine(Path.GetTempPath(), "api-workspace-" + Guid.NewGuid().ToString("N"));
  private readonly IWorkspaceToolGuard _guard = Substitute.For<IWorkspaceToolGuard>();
  private readonly IUserToolPaths _paths = Substitute.For<IUserToolPaths>();
  private WorkspaceToolContext Context => new(new ExecutionWorkspaceInfo(_root, _root, _root, "codex/test", _root, _root,
    DeliverablesPath: Path.Combine(_root, "deliverables"), KnowledgeBasePath: _root), "ExpertDeveloper", "TEST-1", null, Guid.NewGuid());
  private WorkspaceToolRunner Runner => new(_guard, _paths);

  public WorkspaceToolRunnerTests()
  {
    Directory.CreateDirectory(_root);
    Directory.CreateDirectory(Path.Combine(_root, "deliverables"));
  }

  [Fact]
  public async Task ReadWriteDelete_RequiresCurrentHashAndRunsGuards()
  {
    Assert.True((await Runner.InvokeAsync(Context, new("write", Path: "source.txt", Content: "first"), default)).Success);
    var read = await Runner.InvokeAsync(Context, new("read", Path: "source.txt"), default);
    using var document = JsonDocument.Parse(read.Output);
    var hash = document.RootElement.GetProperty("hash").GetString();
    Assert.Equal("first", document.RootElement.GetProperty("content").GetString());
    Assert.False((await Runner.InvokeAsync(Context, new("write", Path: "source.txt", Content: "bad"), default)).Success);
    Assert.True((await Runner.InvokeAsync(Context, new("write", Path: "source.txt", Content: "second", ExpectedHash: hash), default)).Success);
    Assert.False((await Runner.InvokeAsync(Context, new("delete", Path: "source.txt", ExpectedHash: hash), default)).Success);
    var currentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("second")));
    Assert.True((await Runner.InvokeAsync(Context, new("delete", Path: "source.txt", ExpectedHash: currentHash), default)).Success);
    Assert.False(File.Exists(Path.Combine(_root, "source.txt")));
    await _guard.Received().EnsureAllowedAsync(Arg.Any<WorkspaceToolContext>(), Arg.Any<WorkspaceToolCall>(), Arg.Any<string>(), "PreToolUse", Arg.Any<CancellationToken>());
    await _guard.Received().EnsureAllowedAsync(Arg.Any<WorkspaceToolContext>(), Arg.Any<WorkspaceToolCall>(), Arg.Any<string>(), "PostToolUse", Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("../outside.txt")]
  [InlineData(".git/config")]
  [InlineData(".env")]
  [InlineData(".npmrc")]
  public async Task ProtectedPath_IsRejectedWithoutInvokingGuard(string path)
  {
    Assert.False((await Runner.InvokeAsync(Context, new("write", Path: path, Content: "bad"), default)).Success);
    await _guard.DidNotReceiveWithAnyArgs().EnsureAllowedAsync(default!, default!, default!, default!, default);
  }

  [Fact]
  public async Task GuardDenial_DoesNotWriteFile()
  {
    _guard.EnsureAllowedAsync(Arg.Any<WorkspaceToolContext>(), Arg.Any<WorkspaceToolCall>(), Arg.Any<string>(), "PreToolUse", Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("negado pelo hook"));
    var result = await Runner.InvokeAsync(Context, new("write", Path: "source.txt", Content: "bad"), default);
    Assert.False(result.Success);
    Assert.Contains("negado pelo hook", result.Error);
    Assert.False(File.Exists(Path.Combine(_root, "source.txt")));
  }

  [Fact]
  public async Task HookFeedback_IsReturnedToTheAgent()
  {
    _guard.EnsureAllowedAsync(Arg.Any<WorkspaceToolContext>(), Arg.Any<WorkspaceToolCall>(), Arg.Any<string>(), "PostToolUse", Arg.Any<CancellationToken>())
      .Returns("Corrija o conteudo conforme o guardrail.");
    var result = await Runner.InvokeAsync(Context, new("write", Path: "source.txt", Content: "conteudo"), default);
    Assert.True(result.Success);
    Assert.Contains("Corrija o conteudo", result.Output);
  }

  [Fact]
  public async Task ReviewAgent_CannotWriteRepositoryButCanWriteDeliverables()
  {
    var reviewer = Context with { AgentName = "CodeReviewer" };
    Assert.False((await Runner.InvokeAsync(reviewer, new("write", Path: "source.txt", Content: "bad"), default)).Success);
    Assert.True((await Runner.InvokeAsync(reviewer, new("write", Root: "deliverables", Path: "review.md", Content: "parecer"), default)).Success);
  }

  [Fact]
  public async Task Commands_ReportOutputFailuresAndTimeouts()
  {
    Assert.Contains("workspace-ok", (await Runner.InvokeAsync(Context, new("run", Command: "echo workspace-ok"), default)).Output);
    Assert.False((await Runner.InvokeAsync(Context, new("run", Command: "exit 7"), default)).Success);
    var command = OperatingSystem.IsWindows() ? "Start-Sleep -Seconds 10" : "sleep 10";
    var timeout = await Runner.InvokeAsync(Context, new("run", Command: command, TimeoutSeconds: 1), default);
    Assert.False(timeout.Success);
    Assert.Contains("limite", timeout.Error);
  }

  public void Dispose() => Directory.Delete(_root, recursive: true);
}
