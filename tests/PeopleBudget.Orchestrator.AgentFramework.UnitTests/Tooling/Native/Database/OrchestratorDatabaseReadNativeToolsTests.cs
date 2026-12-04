using NSubstitute.ExceptionExtensions;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native.Database;

// Cobre a montagem e a invocacao das ferramentas nativas de leitura de banco.
// O servico de leitura e mockado; validamos o payload serializado e o registro
// no sink (ProvidedAgentTools) herdado de NativeToolSetBase.
public class OrchestratorDatabaseReadNativeToolsTests
{
  private readonly IOrchestratorDatabaseReadService _service = Substitute.For<IOrchestratorDatabaseReadService>();
  private readonly ProvidedAgentTools _sink = new();

  private OrchestratorDatabaseReadNativeTools CreateSut() => new(_service, _sink);

  [Fact]
  public async Task ListCollectionsAsync_ReturnsOperationPayloadAndRecordsSuccess()
  {
    _service.ListCollectionsAsync(Arg.Any<CancellationToken>()).Returns(new List<string> { "agents", "workflows" });
    var sut = CreateSut();

    var output = await sut.ListCollectionsAsync();

    Assert.Contains("list_collections", output);
    Assert.Contains("agents", output);
    var invocation = Assert.Single(_sink.Invocations);
    Assert.True(invocation.Success);
    Assert.Equal("orchestrator_db_read_list_collections", invocation.ToolName);
    Assert.Equal("read", invocation.AccessMode);
  }

  [Fact]
  public async Task FindAsync_PassesDefaultLimitAndSerializesDocuments()
  {
    _service.FindAsync("agents", null, null, 20, Arg.Any<CancellationToken>())
      .Returns(new OrchestratorDatabaseFindResult("agents", new List<string> { "{\"a\":1}", "{\"b\":2}" }));
    var sut = CreateSut();

    var output = await sut.FindAsync("agents");

    Assert.Contains("\"operation\":\"find\"", output);
    Assert.Contains("\"collection\":\"agents\"", output);
    Assert.Contains("\"count\":2", output);
    await _service.Received(1).FindAsync("agents", null, null, 20, Arg.Any<CancellationToken>());
    Assert.Equal("orchestrator_db_read_find", Assert.Single(_sink.Invocations).ToolName);
  }

  [Fact]
  public async Task CountAsync_ReturnsCountPayload()
  {
    _service.CountAsync("agents", "{}", Arg.Any<CancellationToken>()).Returns(5L);
    var sut = CreateSut();

    var output = await sut.CountAsync("agents", "{}");

    Assert.Contains("\"operation\":\"count\"", output);
    Assert.Contains("\"count\":5", output);
    Assert.Equal("orchestrator_db_read_count", Assert.Single(_sink.Invocations).ToolName);
  }

  [Fact]
  public async Task ListCollectionsAsync_ServiceThrows_RecordsFailureAndReturnsMessage()
  {
    _service.ListCollectionsAsync(Arg.Any<CancellationToken>())
      .ThrowsAsync(new InvalidOperationException("db down"));
    var sut = CreateSut();

    var output = await sut.ListCollectionsAsync();

    Assert.Equal("db down", output);
    var invocation = Assert.Single(_sink.Invocations);
    Assert.False(invocation.Success);
    Assert.Equal("db down", invocation.Error);
  }
}
