using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Common;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native.Common;

// NativeToolSetBase e abstrata: exercitamos ExecuteAsync (protegido) atraves de
// subclasses de teste. Cobre o caminho de sucesso (serializacao + registro no
// sink), o caminho de excecao e a virtualidade de Serialize.
public class NativeToolSetBaseTests
{
  private sealed class TestToolSet : NativeToolSetBase
  {
    public TestToolSet(ProvidedAgentTools sink) : base(sink) { }
    public Task<string> Run(string tool, string mode, Func<Task<object>> action) => ExecuteAsync(tool, mode, action);
  }

  private sealed class CustomSerializeToolSet : NativeToolSetBase
  {
    public CustomSerializeToolSet(ProvidedAgentTools sink) : base(sink) { }
    public Task<string> Run(string tool, string mode, Func<Task<object>> action) => ExecuteAsync(tool, mode, action);
    protected override string Serialize(object result) => "CUSTOM:" + result;
  }

  [Fact]
  public async Task ExecuteAsync_Success_SerializesResultAndRecordsSuccess()
  {
    var sink = new ProvidedAgentTools();
    var sut = new TestToolSet(sink);

    var output = await sut.Run("my_tool", "read", () => Task.FromResult<object>(new { name = "x", value = 3 }));

    Assert.Contains("\"name\":\"x\"", output);
    Assert.Contains("\"value\":3", output);
    var invocation = Assert.Single(sink.Invocations);
    Assert.True(invocation.Success);
    Assert.Equal("my_tool", invocation.ToolName);
    Assert.Equal("read", invocation.AccessMode);
    Assert.Equal("native", invocation.ServerName);
    Assert.Equal("agent-native-csharp-tool", invocation.InvocationSource);
    Assert.Equal(output, invocation.Output);
  }

  [Fact]
  public async Task ExecuteAsync_ActionThrows_ReturnsMessageAndRecordsFailure()
  {
    var sink = new ProvidedAgentTools();
    var sut = new TestToolSet(sink);

    var output = await sut.Run("bad_tool", "write", () => throw new InvalidOperationException("boom"));

    Assert.Equal("boom", output);
    var invocation = Assert.Single(sink.Invocations);
    Assert.False(invocation.Success);
    Assert.Equal("boom", invocation.Error);
    Assert.Equal(string.Empty, invocation.Output);
    Assert.Equal("write", invocation.AccessMode);
  }

  [Fact]
  public async Task ExecuteAsync_UsesOverriddenSerialize()
  {
    var sink = new ProvidedAgentTools();
    var sut = new CustomSerializeToolSet(sink);

    var output = await sut.Run("t", "read", () => Task.FromResult<object>("payload"));

    Assert.Equal("CUSTOM:payload", output);
    Assert.Equal("CUSTOM:payload", Assert.Single(sink.Invocations).Output);
  }
}
