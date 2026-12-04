using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;

// Alias para evitar colisao: o namespace de teste esta aninhado sob
// PeopleBudget.Orchestrator.AgentFramework, que possui o sub-namespace
// "Options", ofuscando a classe estatica Microsoft.Extensions.Options.Options.
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Factories;

public class AgentExecutionRunOptionsFactoryTests
{
  [Theory]
  [InlineData("gpt-5.3-codex")]
  [InlineData("gpt-5")]
  [InlineData("o3")]
  public void Create_ReasoningModel_DoesNotSendUnsupportedTemperature(string model)
  {
    var request = ExecutionTestFactory.CreateRequest();
    request = request with { LlmConfig = request.LlmConfig with { ModelName = model } };
    Assert.Null(CreateFactory(16384).Create(request).ChatOptions!.Temperature);
  }

  private static AgentExecutionRunOptionsFactory CreateFactory(int maxOutputTokensCap)
  {
    var options = new AgentFrameworkOptions();
    options.OpenAI.MaxOutputTokensCap = maxOutputTokensCap;
    var logger = Substitute.For<ILogger<AgentExecutionRunOptionsFactory>>();
    return new AgentExecutionRunOptionsFactory(MsOptions.Create(options), logger);
  }

  [Fact]
  public void Create_UsesConfiguredTemperatureAndCap()
  {
    var factory = CreateFactory(maxOutputTokensCap: 16384);
    var request = ExecutionTestFactory.CreateRequest();

    var result = factory.Create(request);

    // Temperatura/max tokens deixaram de ser por-agente (M106): usam defaults de config.
    Assert.Equal("system instructions", result.ChatOptions!.Instructions);
    Assert.Equal(0.3f, result.ChatOptions.Temperature!.Value);
    Assert.Equal(16384, result.ChatOptions.MaxOutputTokens!.Value);
  }

  [Fact]
  public void Create_WhenRequestedAboveCap_CapsToConfiguredValue()
  {
    var factory = CreateFactory(maxOutputTokensCap: 100);
    var request = ExecutionTestFactory.CreateRequest();

    var result = factory.Create(request);

    // Pedido default acima do cap -> efetivo = 100 (ramo do warning de cap).
    Assert.Equal(100, result.ChatOptions!.MaxOutputTokens!.Value);
  }

  [Fact]
  public void Create_WhenCapIsZeroOrLess_FloorsCapAtOne()
  {
    var factory = CreateFactory(maxOutputTokensCap: 0);
    var request = ExecutionTestFactory.CreateRequest();

    var result = factory.Create(request);

    // Math.Max(1, 0) = 1 -> cap efetivo = 1.
    Assert.Equal(1, result.ChatOptions!.MaxOutputTokens!.Value);
  }
}
