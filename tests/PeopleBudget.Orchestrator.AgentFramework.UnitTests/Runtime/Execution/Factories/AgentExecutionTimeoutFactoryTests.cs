using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Factories;

public class AgentExecutionTimeoutFactoryTests
{
  private static AgentExecutionTimeoutFactory CreateFactory(
    int apiTimeoutMinutes = 5,
    int cliTimeoutMinutes = 60)
  {
    var options = new AgentFrameworkOptions();
    options.OpenAI.TimeoutMinutes = apiTimeoutMinutes;
    options.ExecutionRoute.CliTimeoutMinutes = cliTimeoutMinutes;
    return new AgentExecutionTimeoutFactory(MsOptions.Create(options));
  }

  [Theory]
  [InlineData(5, 5)]
  [InlineData(10, 10)]
  [InlineData(0, 1)]
  [InlineData(-3, 1)]
  public void GetTimeoutMinutes_ApiRoute_UsesOpenAiTimeoutFlooredAtOne(int configured, int expected)
  {
    var factory = CreateFactory(apiTimeoutMinutes: configured);

    Assert.Equal(expected, factory.GetTimeoutMinutes(isCliRoute: false));
  }

  [Theory]
  [InlineData(60, 60)]
  [InlineData(120, 120)]
  [InlineData(0, 1)]
  [InlineData(-3, 1)]
  public void GetTimeoutMinutes_CliRoute_UsesCliTimeoutFlooredAtOne(int configured, int expected)
  {
    var factory = CreateFactory(cliTimeoutMinutes: configured);

    Assert.Equal(expected, factory.GetTimeoutMinutes(isCliRoute: true));
  }

  [Fact]
  public void GetTimeoutMinutes_RoutesUseIndependentSettings()
  {
    var factory = CreateFactory(apiTimeoutMinutes: 5, cliTimeoutMinutes: 90);

    Assert.Equal(5, factory.GetTimeoutMinutes(isCliRoute: false));
    Assert.Equal(90, factory.GetTimeoutMinutes(isCliRoute: true));
  }

  [Fact]
  public void Create_ReturnsSourceLinkedToInputToken()
  {
    var factory = CreateFactory();
    using var input = new CancellationTokenSource();

    using var cts = factory.Create(isCliRoute: false, input.Token);

    // Nao cancela de imediato (timeout de minutos).
    Assert.False(cts.IsCancellationRequested);

    // Encadeado: cancelar o token de entrada cancela o CTS retornado.
    input.Cancel();
    Assert.True(cts.IsCancellationRequested);
  }

  [Fact]
  public void Create_WithNoneToken_ReturnsUncancelledSource()
  {
    var factory = CreateFactory();

    using var cts = factory.Create(isCliRoute: true, CancellationToken.None);

    Assert.NotNull(cts);
    Assert.False(cts.IsCancellationRequested);
  }
}
