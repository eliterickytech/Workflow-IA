using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PeopleBudget.Orchestrator.AgentFramework.Mcp;
using PeopleBudget.Orchestrator.AgentFramework.Configuration;
using PeopleBudget.Orchestrator.AgentFramework.Providers.OpenAI.Contracts;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Composition;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Factories;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Models;
using PeopleBudget.Orchestrator.AgentFramework.Runtime.Execution.Routing;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Models.Execution;
using PeopleBudget.Orchestrator.Application.Configuration;
using PeopleBudget.Orchestrator.TestCommon.Prompts;
using PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution.Routing;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PeopleBudget.Orchestrator.AgentFramework.UnitTests.Runtime.Execution;

// Captura o prompt textual que chega ao ICliSessionManager quando o cenario
// golden atravessa a rota unificada MAF (backend -> ChatClientAgent
// -> ChatClientRouter real -> CliChatClient -> CliPromptRenderer).
internal static class CliPromptCapture
{
  public static AgentExecutionRequest CreateRequest(PromptGoldenScenario scenario, ComposedAgentContext composed)
    => new(
      scenario.Agent,
      PromptGoldenScenario.Activity,
      PromptGoldenScenario.ActivityContext,
      scenario.Projects,
      scenario.Workflow,
      scenario.Step,
      new ComposedPromptContext(composed.Instructions, composed.Messages, composed.EstimatedTokens),
      new ResolvedLlmConfig(string.Empty, "claude", null, "golden", "anthropic"),
      scenario.Workspace,
      ExecutionId: PromptGoldenScenario.ExecutionGuid,
      ActivityId: PromptGoldenScenario.ActivityGuid);

  public static async Task<string> RunThroughMafBackendAsync(AgentExecutionRequest request)
  {
    var (sessions, captured) = CreateCapturingSessionManager();
    var options = MsOptions.Create(new AgentFrameworkOptions());
    var router = new ChatClientRouter(
      sessions,
      Substitute.For<IAgentConnectionInfoResolver>(),
      Substitute.For<IOpenAIChatClientFactory>(),
      options,
      MsOptions.Create(new CliLauncherOptions()),
      NullLoggerFactory.Instance, promptTemplates: PromptTemplateFixture.CreateRepository());

    // Provider vazio: o golden do prompt CLI nao inclui a secao de tools
    // textualizadas (cenario com tools tem teste dedicado no renderer).
    var toolProvider = Substitute.For<IAgentToolProvider>();
    toolProvider
      .CreateAsync(Arg.Any<AgentExecutionRequest>(), Arg.Any<CancellationToken>())
      .Returns(new ProvidedAgentTools(Array.Empty<AITool>()));

    var backend = new MicrosoftAgentFrameworkExecutionBackend(
      router,
      toolProvider,
      new AgentExecutionRunOptionsFactory(options, NullLogger<AgentExecutionRunOptionsFactory>.Instance),
      new AgentExecutionResultFactory(),
      new AgentExecutionTimeoutFactory(options),
      NullLogger<MicrosoftAgentFrameworkExecutionBackend>.Instance);

    var result = await backend.ExecuteAsync(request);

    Assert.True(result.Success);
    return Assert.Single(captured);
  }


  private static (ICliSessionManager Sessions, List<string> CapturedPrompts) CreateCapturingSessionManager()
  {
    var captured = new List<string>();
    var sessions = Substitute.For<ICliSessionManager>();
    sessions
      .RunToCompletionAsync(
        Arg.Any<string>(), Arg.Any<string>(), Arg.Do<string>(captured.Add),
        Arg.Any<string>(), Arg.Any<CancellationToken>(),
        Arg.Any<string?>(), Arg.Any<Shared.Hooks.CliExecutionRole?>())
      .Returns(new CliRunResult("golden-session", 0, "golden output", TimeSpan.Zero));
    return (sessions, captured);
  }
}
