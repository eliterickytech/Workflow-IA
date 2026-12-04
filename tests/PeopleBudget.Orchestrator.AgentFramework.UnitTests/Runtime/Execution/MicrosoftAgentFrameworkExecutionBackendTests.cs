using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.Cli;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;

public class MicrosoftAgentFrameworkExecutionBackendTests
{
  private readonly IChatClientRouter _router = Substitute.For<IChatClientRouter>();
  private readonly IAgentToolProvider _toolProvider = Substitute.For<IAgentToolProvider>();
  private readonly IChatClient _chatClient = Substitute.For<IChatClient>();

  private static AgentExecutionRequest RequestWithProvider(string? providerName = null)
    => ExecutionTestFactory.CreateRequest(
      llmConfig: new ResolvedLlmConfig("test-key", "gpt-4o-mini", null, "unit-test", providerName));

  private MicrosoftAgentFrameworkExecutionBackend CreateBackend(
    ExecutionRouteOptions? route = null)
  {
    // Factories reais (deterministicas): o teste exercita o wiring fiel do
    // backend com run options M106, result factory e timeout de config.
    var options = MsOptions.Create(new AgentFrameworkOptions
    {
      ExecutionRoute = route ?? new ExecutionRouteOptions()
    });

    return new MicrosoftAgentFrameworkExecutionBackend(
      _router,
      _toolProvider,
      new AgentExecutionRunOptionsFactory(options, NullLogger<AgentExecutionRunOptionsFactory>.Instance),
      new AgentExecutionResultFactory(),
      new AgentExecutionTimeoutFactory(options),
      NullLogger<MicrosoftAgentFrameworkExecutionBackend>.Instance);
  }

  private void SetupRoute(bool isCli, string routeName, string output = "saida do agente")
  {
    _router
      .ResolveAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new ResolvedChatClientRoute(_chatClient, routeName, isCli, isCli ? "claude" : null));
    _chatClient
      .GetResponseAsync(
        Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
      .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant, output)));
    _toolProvider
      .CreateAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new ProvidedAgentTools());
  }

  [Fact]
  public void Name_IsMicrosoftAgentsOpenAi()
  {
    Assert.Equal("microsoft-agents-openai", CreateBackend().Name);
  }

  [Fact]
  public async Task ExecuteAsync_RotaApi_ShouldCarregarToolsDoProvider()
  {
    SetupRoute(isCli: false, routeName: "api:openai");
    var backend = CreateBackend();

    var result = await backend.ExecuteAsync(ExecutionTestFactory.CreateRequest());

    Assert.True(result.Success);
    Assert.Equal("saida do agente", result.Output);
    await _toolProvider.Received(1)
      .CreateAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_RotaCli_ShouldCarregarToolsDoProvider()
  {
    // RIC-61 I7: tools SEMPRE em ChatOptions.Tools — a rota CLI tambem carrega
    // o provider e o CliPromptRenderer textualiza a lista.
    SetupRoute(isCli: true, routeName: "cli:claude");
    var backend = CreateBackend();

    var result = await backend.ExecuteAsync(RequestWithProvider("anthropic"));

    Assert.True(result.Success);
    await _toolProvider.Received(1)
      .CreateAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>());
  }

  [Fact]
  public async Task ExecuteAsync_Sucesso_ShouldAplicarTrimNoOutput()
  {
    SetupRoute(isCli: false, routeName: "api:openai", output: "  saida com espacos  ");
    var backend = CreateBackend();

    var result = await backend.ExecuteAsync(ExecutionTestFactory.CreateRequest());

    Assert.Equal("saida com espacos", result.Output);
  }

  [Fact]
  public async Task ExecuteAsync_ClientLancaCliChatException_ShouldRetornarFalhaComExitCode()
  {
    SetupRoute(isCli: true, routeName: "cli:claude");
    _chatClient
      .GetResponseAsync(
        Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
      .Returns<ChatResponse>(_ => throw new CliChatException("claude", 7, "output de erro"));
    var backend = CreateBackend();

    var result = await backend.ExecuteAsync(RequestWithProvider("anthropic"));

    Assert.False(result.Success);
    Assert.Equal(7, result.ExitCode);
    Assert.Contains("exit code 7", result.Error);
  }

  [Fact]
  public async Task ExecuteAsync_ShouldMontarChatOptionsComDefaultsDeConfig()
  {
    // M106: temperatura/max tokens deixaram de ser por-agente — vem das options.
    SetupRoute(isCli: false, routeName: "api:openai");
    var backend = CreateBackend();
    var request = ExecutionTestFactory.CreateRequest();

    await backend.ExecuteAsync(request);

    await _chatClient.Received(1).GetResponseAsync(
      Arg.Is<IEnumerable<ChatMessage>>(messages =>
        messages.Single().Text == "user request"),
      Arg.Is<ChatOptions>(options =>
        options.Instructions == "system instructions" &&
        options.MaxOutputTokens == new OpenAIProviderOptions().MaxOutputTokensCap),
      Arg.Any<CancellationToken>());
  }

  [Theory]
  [InlineData("microsoft-agents-openai", true)]
  [InlineData("MAF", true)]
  [InlineData("openai", true)]
  [InlineData("claude-cli", true)]
  [InlineData("codex-cli", true)]
  [InlineData("gemini-cli", true)]
  [InlineData("copilot-cli", true)]
  [InlineData("azure-openai", true)]
  [InlineData("", false)]
  public void CanHandle_DefaultUnificado_ShouldAceitarNomesMafECli(string name, bool expected)
  {
    // RIC-61 I3: backend unico — claude-cli e demais nomes CLI roteiam
    // incondicionalmente para este backend (legado e flag removidos).
    Assert.Equal(expected, CreateBackend().CanHandle(name));
  }
}
