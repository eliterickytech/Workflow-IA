using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Tooling.Native.Database;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Models.Data;
namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Tooling.Native.Database;

public class OrchestratorDatabaseReadNativeToolFactoryTests
{
  [Fact]
  public async Task Create_WiresServiceIntoToolSet()
  {
    var service = Substitute.For<IOrchestratorDatabaseReadService>();
    service.ListCollectionsAsync(Arg.Any<CancellationToken>()).Returns(new List<string> { "c1" });
    var factory = new OrchestratorDatabaseReadNativeToolFactory(service);
    var sink = new ProvidedAgentTools();

    var tools = factory.Create(sink);
    var output = await tools.ListCollectionsAsync();

    Assert.NotNull(tools);
    Assert.Contains("c1", output);
    await service.Received(1).ListCollectionsAsync(Arg.Any<CancellationToken>());
  }
}
